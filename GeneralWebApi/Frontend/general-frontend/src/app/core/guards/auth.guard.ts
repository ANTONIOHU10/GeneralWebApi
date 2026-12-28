import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { TokenService } from '@core/services/token.service';
import { AuthService } from '@core/services/auth.service';
import {
  ConnectionError,
  ConnectionService,
} from '@core/services/connection.service';
import { firstValueFrom } from 'rxjs';

export const authGuard: CanActivateFn = async (_route, state) => {
  const token = inject(TokenService);
  const router = inject(Router);
  const auth = inject(AuthService);
  const connection = inject(ConnectionService);

  // If no token at all, redirect to login
  if (!token.isAuthenticated()) {
    router.navigate(['/login']);
    return false;
  }

  // If token is expired, try to refresh it
  if (token.isExpired()) {
    const refreshToken = token.getRefreshToken();

    if (refreshToken) {
      try {
        await firstValueFrom(auth.refreshToken({ refreshToken }));
        return true;
      } catch (error) {
        console.error('🔒 AuthGuard: Token refresh failed', error);
        // Without a connection the session may still be valid, so keep it
        if (error instanceof ConnectionError) {
          connection.showErrorPage(state.url);
          return false;
        }
        // Clear all tokens and redirect to login
        token.clearAllTokens();
        router.navigate(['/login']);
        return false;
      }
    } else {
      token.clearAllTokens();
      router.navigate(['/login']);
      return false;
    }
  }

  return true;
};
