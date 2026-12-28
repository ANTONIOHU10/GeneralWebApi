import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
} from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '@core/services/auth.service';
import {
  ConnectionError,
  ConnectionService,
} from '@core/services/connection.service';
import { TokenService } from '@core/services/token.service';
import { authGuard } from './auth.guard';

/** A token that ends in so many seconds; its signature is not checked here */
function createToken(seconds: number): string {
  const exp = Math.floor(Date.now() / 1000) + seconds;
  return `x.${btoa(JSON.stringify({ exp }))}.x`;
}

describe('authGuard', () => {
  let tokens: TokenService;
  const navigate = vi.fn();
  const refreshToken = vi.fn();
  const showErrorPage = vi.fn();

  beforeEach(() => {
    [navigate, refreshToken, showErrorPage].forEach(mock => mock.mockReset());
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    TestBed.configureTestingModule({
      providers: [
        { provide: Router, useValue: { navigate } },
        { provide: AuthService, useValue: { refreshToken } },
        { provide: ConnectionService, useValue: { showErrorPage } },
      ],
    });
    tokens = TestBed.inject(TokenService);
  });

  const canOpen = () =>
    TestBed.runInInjectionContext(() =>
      authGuard(
        {} as ActivatedRouteSnapshot,
        { url: '/private/leave' } as RouterStateSnapshot
      )
    );

  it('leads to the login without a session', async () => {
    expect(await canOpen()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('opens the page with a valid session', async () => {
    tokens.setAccessToken(createToken(60));
    expect(await canOpen()).toBe(true);
    expect(refreshToken).not.toHaveBeenCalled();
  });

  it('renews an expired session first', async () => {
    tokens.setAccessToken(createToken(-1));
    tokens.setRefreshToken('refresh');
    refreshToken.mockReturnValue(of({}));
    expect(await canOpen()).toBe(true);
    expect(refreshToken).toHaveBeenCalledWith({ refreshToken: 'refresh' });
  });

  it('ends the session when it cannot be renewed', async () => {
    tokens.setAccessToken(createToken(-1));
    tokens.setRefreshToken('refresh');
    refreshToken.mockReturnValue(throwError(() => new Error('refused')));
    expect(await canOpen()).toBe(false);
    expect(tokens.getRefreshToken()).toBeNull();
    expect(navigate).toHaveBeenCalledWith(['/login']);
  });

  it('keeps the session when the server cannot be reached', async () => {
    tokens.setAccessToken(createToken(-1));
    tokens.setRefreshToken('refresh');
    refreshToken.mockReturnValue(throwError(() => new ConnectionError()));
    expect(await canOpen()).toBe(false);
    expect(tokens.getRefreshToken()).toBe('refresh');
    expect(showErrorPage).toHaveBeenCalledWith('/private/leave');
  });
});
