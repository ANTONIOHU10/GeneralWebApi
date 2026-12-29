// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/connection.service.ts
import { Injectable, inject, signal } from '@angular/core';
import { HttpContextToken } from '@angular/common/http';
import { Location } from '@angular/common';
import { Router } from '@angular/router';
import { RuntimeConfigService } from '@core/config/runtime-config.service';

/**
 * Thrown instead of a generic error when the backend cannot be reached,
 * so callers can tell "no connection" from "the backend refused the request"
 */
export class ConnectionError extends Error {}

/**
 * Marks background requests (e.g. polling): when they fail,
 * the user stays on the current page
 */
export const BACKGROUND_REQUEST = new HttpContextToken<boolean>(() => false);

@Injectable({ providedIn: 'root' })
export class ConnectionService {
  private router = inject(Router);
  private location = inject(Location);
  private runtimeConfig = inject(RuntimeConfigService);

  static readonly ERROR_PAGE = '/service-unavailable';

  /** The browser has no network. It says nothing about the server */
  readonly offline = signal(!navigator.onLine);

  constructor() {
    window.addEventListener('offline', () => this.offline.set(true));
    window.addEventListener('online', () => this.offline.set(false));
  }

  /**
   * Status 0 means no answer at all. When the backend is down, a proxy in front of it
   * answers with one of the other statuses (the Angular dev server uses 500).
   * The backend itself always sends its errors as JSON.
   */
  isUnreachable(status: number, contentType?: string | null): boolean {
    if (status === 0) {
      return true;
    }
    return (
      [500, 502, 503, 504].includes(status) && !contentType?.includes('json')
    );
  }

  /**
   * Go to the error page and remember the page to return to
   */
  showErrorPage(returnUrl = this.location.path()): void {
    if (returnUrl.startsWith(ConnectionService.ERROR_PAGE)) {
      return;
    }
    this.router.navigate([ConnectionService.ERROR_PAGE], {
      queryParams: { returnUrl },
    });
  }

  /**
   * Check whether the backend answers again
   */
  async checkConnection(): Promise<boolean> {
    // The API URL could not be loaded if the backend was already down at startup
    await this.runtimeConfig.load();

    try {
      // Any answer from the backend is enough, also a 401
      const response = await fetch(
        `${this.runtimeConfig.config.apiUrl}/health`,
        { cache: 'no-store', signal: AbortSignal.timeout(10000) }
      );
      return !this.isUnreachable(
        response.status,
        response.headers.get('content-type')
      );
    } catch {
      return false;
    }
  }
}
