import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { TokenService } from '@core/services/token.service';
import { AuthService } from '@core/services/auth.service';
import { ConnectionError } from '@core/services/connection.service';
import { catchError, switchMap, throwError } from 'rxjs';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const tokenService = inject(TokenService);
  const authService = inject(AuthService);
  const router = inject(Router);

  const withToken = (accessToken: string) =>
    request.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } });

  const token = tokenService.getAccessToken();

  // On these endpoints a 401 means wrong credentials, not an expired access token
  const isCredentialsCall =
    request.url.includes('/auth/login') ||
    request.url.includes('/auth/refresh');

  // The session cannot be renewed: go back to the login page
  const endSession = () => {
    tokenService.clearAllTokens();
    if (window.location.pathname.startsWith('/private')) {
      router.navigate(['/login']);
    }
  };

  // send the request with the access token to the next interceptor (or to the backend)
  return next(token ? withToken(token) : request).pipe(
    catchError((error: HttpErrorResponse) => {
      if (error.status !== 401 || isCredentialsCall) {
        return throwError(() => error);
      }

      // Another request already renewed the token while this one was on its way
      const currentToken = tokenService.getAccessToken();
      if (currentToken && currentToken !== token) {
        return next(withToken(currentToken));
      }

      const refreshToken = tokenService.getRefreshToken();
      if (!refreshToken) {
        endSession();
        return throwError(() => error);
      }

      // Renew the tokens, then send the original request again
      return authService.refreshToken({ refreshToken }).pipe(
        catchError(refreshError => {
          // The session may still be valid: only the backend can reject it
          if (refreshError instanceof ConnectionError) {
            return throwError(() => refreshError);
          }
          endSession();
          return throwError(() => error);
        }),
        switchMap(data => next(withToken(data.token.accessToken)))
      );
    })
  );
};
