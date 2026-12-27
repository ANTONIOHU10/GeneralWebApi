import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { BaseHttpService } from './base-http.service';
import { TokenService } from './token.service';

export interface TwoFactorStatus {
  /** Null while it is off */
  enabledAt?: string | null;
  recoveryCodesLeft: number;
}

export interface TwoFactorSetup {
  /** To type into the app if the QR code cannot be scanned */
  secret: string;
  /** Address of the image */
  qrCode: string;
}

/**
 * Two-factor authentication: of the current user, and its reset for others by an admin.
 * A code is one of the authenticator app or a recovery code.
 */
@Injectable({
  providedIn: 'root',
})
export class TwoFactorService extends BaseHttpService {
  private tokenService = inject(TokenService);
  private readonly endpoint = '/auth/two-factor';

  getStatus(): Observable<TwoFactorStatus> {
    return this.get<TwoFactorStatus>(this.endpoint);
  }

  startSetup(password: string): Observable<TwoFactorSetup> {
    return this.post<TwoFactorSetup>(`${this.endpoint}/setup`, { password });
  }

  /** Returns the recovery codes. The other sessions of the user are signed out. */
  enable(code: string): Observable<string[]> {
    return this.post<string[]>(`${this.endpoint}/enable`, {
      code,
      refreshToken: this.tokenService.getRefreshToken(),
    });
  }

  disable(code: string): Observable<boolean> {
    return this.post<boolean>(`${this.endpoint}/disable`, { code });
  }

  /** Returns new recovery codes, the earlier ones stop working */
  renewRecoveryCodes(code: string): Observable<string[]> {
    return this.post<string[]>(`${this.endpoint}/recovery-codes`, { code });
  }

  getStatusOf(userId: number): Observable<TwoFactorStatus> {
    return this.get<TwoFactorStatus>(`/users/${userId}/two-factor`);
  }

  reset(userId: number): Observable<boolean> {
    return this.post<boolean>(`/users/${userId}/two-factor/reset`, {});
  }
}
