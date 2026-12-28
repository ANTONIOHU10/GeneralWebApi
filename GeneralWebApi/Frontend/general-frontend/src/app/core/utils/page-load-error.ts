// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/utils/page-load-error.ts
import { inject } from '@angular/core';
import { DOCUMENT } from '@angular/common';
import { NavigationError } from '@angular/router';
import { ConnectionService } from '@core/services/connection.service';

const KEY = 'page_load_retry';
const RETRY_AFTER_MS = 30_000;

// Chrome and Edge, Firefox, Safari
const MISSING_FILE =
  /dynamically imported module|importing a module script failed/i;

/**
 * The file of a page could not be downloaded. Without a connection the error page
 * is shown. Otherwise a new version was published while this one was open and the
 * file is gone, so the address is loaded again, with the new version
 */
export function handlePageLoadError({ error, url }: NavigationError): void {
  if (!MISSING_FILE.test(error?.message ?? '')) return;
  const connection = inject(ConnectionService);
  const { location, sessionStorage } = inject(DOCUMENT).defaultView!;

  void connection.checkConnection().then(isConnected => {
    // Once: if the new version has the same problem, it would never end
    const last = Number(sessionStorage.getItem(KEY));
    if (!isConnected || Date.now() - last < RETRY_AFTER_MS) {
      connection.showErrorPage(url);
      return;
    }
    sessionStorage.setItem(KEY, String(Date.now()));
    location.assign(url);
  });
}
