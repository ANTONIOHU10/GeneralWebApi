import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { NavigationError } from '@angular/router';
import { ConnectionService } from '@core/services/connection.service';
import { handlePageLoadError } from './page-load-error';

describe('a page whose file cannot be downloaded', () => {
  const assign = vi.fn();
  const connection = { checkConnection: vi.fn(), showErrorPage: vi.fn() };
  let stored: string | null;

  const fail = async (
    message = 'Failed to fetch dynamically imported module: /chunk-A.js'
  ) => {
    TestBed.runInInjectionContext(() =>
      handlePageLoadError(
        new NavigationError(1, '/private/budgets', new Error(message))
      )
    );
    await Promise.resolve();
    await Promise.resolve();
  };

  beforeEach(() => {
    vi.clearAllMocks();
    stored = null;
    connection.checkConnection.mockResolvedValue(true);
    const defaultView = {
      location: { assign },
      sessionStorage: {
        getItem: () => stored,
        setItem: (_: string, value: string) => (stored = value),
      },
    };
    TestBed.configureTestingModule({
      providers: [
        { provide: DOCUMENT, useValue: { defaultView } },
        { provide: ConnectionService, useValue: connection },
      ],
    });
  });

  it('is loaded again with the new version, but only once', async () => {
    await fail();
    expect(assign).toHaveBeenCalledExactlyOnceWith('/private/budgets');
    await fail();
    expect(assign).toHaveBeenCalledTimes(1);
    expect(connection.showErrorPage).toHaveBeenCalledWith('/private/budgets');
  });

  it('leads to the error page without a connection', async () => {
    connection.checkConnection.mockResolvedValue(false);
    await fail();
    expect(assign).not.toHaveBeenCalled();
    expect(connection.showErrorPage).toHaveBeenCalledWith('/private/budgets');
  });

  it('is not confused with an error in the page', async () => {
    await fail('Cannot read properties of undefined');
    expect(connection.checkConnection).not.toHaveBeenCalled();
  });
});
