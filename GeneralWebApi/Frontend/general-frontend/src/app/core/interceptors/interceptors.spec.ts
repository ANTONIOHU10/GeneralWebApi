import {
  HttpClient,
  HttpContext,
  provideHttpClient,
  withInterceptors,
} from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideTranslationKeys } from '../../../testing/translation';
import { RuntimeConfigService } from '@core/config/runtime-config.service';
import {
  BACKGROUND_REQUEST,
  ConnectionError,
} from '@core/services/connection.service';
import { TokenService } from '@core/services/token.service';
import { ApiError } from '@core/utils/api-error';
import { authInterceptor } from './auth.interceptor';
import { httpErrorInterceptor } from './http-error.interceptor';

const REFRESH = '/api/v1/auth/refresh';
const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };

describe('HTTP interceptors', () => {
  let http: HttpClient;
  let api: HttpTestingController;
  let tokens: TokenService;
  const navigate = vi.fn();

  beforeEach(() => {
    navigate.mockReset();
    TestBed.configureTestingModule({
      providers: [
        // Same order as in app.config.ts
        provideHttpClient(
          withInterceptors([httpErrorInterceptor, authInterceptor])
        ),
        provideHttpClientTesting(),
        provideTranslationKeys(),
        { provide: Router, useValue: { navigate } },
        {
          provide: RuntimeConfigService,
          useValue: { config: { apiUrl: '/api/v1' } },
        },
      ],
    });
    http = TestBed.inject(HttpClient);
    api = TestBed.inject(HttpTestingController);
    tokens = TestBed.inject(TokenService);
    window.history.replaceState(null, '', '/private/employees');
  });

  afterEach(() => api.verify());

  /** Sends a request and keeps what comes back */
  function send(url: string, request = http.get(url)) {
    const result: { data?: unknown; error?: unknown } = {};
    request.subscribe({
      next: data => (result.data = data),
      error: error => (result.error = error),
    });
    return result;
  }

  function answerRefresh() {
    api.expectOne(REFRESH).flush({
      success: true,
      data: { token: { accessToken: 'new', refreshToken: 'refresh-2' } },
    });
  }

  describe('session', () => {
    beforeEach(() => {
      tokens.setAccessToken('old');
      tokens.setRefreshToken('refresh-1');
    });

    it('renews an expired session and sends the request again', () => {
      const result = send('/a');
      const first = api.expectOne('/a');
      expect(first.request.headers.get('Authorization')).toBe('Bearer old');
      first.flush(null, UNAUTHORIZED);

      answerRefresh();
      const again = api.expectOne('/a');
      expect(again.request.headers.get('Authorization')).toBe('Bearer new');
      again.flush('ok');
      expect(result.data).toBe('ok');
      expect(tokens.getRefreshToken()).toBe('refresh-2');
    });

    it('renews it only once for several requests at the same time', () => {
      const results = [send('/a'), send('/b')];
      api.expectOne('/a').flush(null, UNAUTHORIZED);
      api.expectOne('/b').flush(null, UNAUTHORIZED);

      answerRefresh(); // expectOne fails if there were two
      api.expectOne('/a').flush('a');
      api.expectOne('/b').flush('b');
      expect(results.map(result => result.data)).toEqual(['a', 'b']);
    });

    it('uses the new token when another request renewed it meanwhile', () => {
      const result = send('/slow');
      const slow = api.expectOne('/slow');
      tokens.setAccessToken('new');
      slow.flush(null, UNAUTHORIZED);

      const again = api.expectOne('/slow');
      expect(again.request.headers.get('Authorization')).toBe('Bearer new');
      again.flush('ok');
      expect(result.data).toBe('ok');
    });

    it('goes to the login when the API refuses to renew it', () => {
      const result = send('/a');
      api.expectOne('/a').flush(null, UNAUTHORIZED);
      api.expectOne(REFRESH).flush(null, UNAUTHORIZED);

      expect(result.error).toBeInstanceOf(ApiError);
      expect(tokens.getAccessToken()).toBeNull();
      expect(navigate).toHaveBeenCalledWith(['/login']);
    });

    it('keeps the session when the server cannot be reached', () => {
      const result = send('/a');
      api.expectOne('/a').flush(null, UNAUTHORIZED);
      api.expectOne(REFRESH).error(new ProgressEvent('error'));

      expect(result.error).toBeInstanceOf(ConnectionError);
      expect(tokens.getRefreshToken()).toBe('refresh-1');
      expect(navigate).not.toHaveBeenCalledWith(['/login']);
    });

    it('does not renew it for a wrong password', () => {
      send('/api/v1/auth/login', http.post('/api/v1/auth/login', {}));
      api.expectOne('/api/v1/auth/login').flush(null, UNAUTHORIZED);
      api.expectNone(REFRESH);
    });
  });

  describe('errors', () => {
    const BAD_REQUEST = { status: 400, statusText: 'Bad Request' };

    it.each([
      [
        'the message',
        { message: ' Too long ', error: 'Invalid argument' },
        'Too long',
      ],
      [
        'the title without a useful message',
        { message: 'Operation failed', error: 'Not found' },
        'Not found',
      ],
      [
        'the errors of each field',
        { errors: { Name: ['is required', 'is short'], Day: ['is wrong'] } },
        'Name: is required, is short; Day: is wrong',
      ],
      ['the status without a text', { other: 1 }, 'Bad Request'],
    ])('shows %s', (_name, body, expected) => {
      const result = send('/a');
      api.expectOne('/a').flush(body, BAD_REQUEST);
      expect(result.error).toMatchObject({ message: expected, status: 400 });
    });

    it('shows the error page when a page cannot load its data', () => {
      const result = send('/a');
      api.expectOne('/a').error(new ProgressEvent('error'));
      expect(result.error).toBeInstanceOf(ConnectionError);
      expect(navigate).toHaveBeenCalledWith(
        ['/service-unavailable'],
        expect.anything()
      );
    });

    it('stays on the page when saving or a background request fails', () => {
      send('/save', http.post('/save', {}));
      api.expectOne('/save').error(new ProgressEvent('error'));
      const context = new HttpContext().set(BACKGROUND_REQUEST, true);
      send('/poll', http.get('/poll', { context }));
      api.expectOne('/poll').error(new ProgressEvent('error'));
      expect(navigate).not.toHaveBeenCalled();
    });

    it('takes an error of the API itself not for a missing connection', () => {
      const result = send('/a');
      api.expectOne('/a').flush(
        { message: 'Internal error' },
        {
          status: 500,
          statusText: 'Error',
          headers: { 'content-type': 'application/json' },
        }
      );
      expect(result.error).toBeInstanceOf(ApiError);
      expect(navigate).not.toHaveBeenCalled();
    });
  });
});
