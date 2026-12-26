import { Injectable, inject } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { environment } from '@environments/environment';
import { RuntimeConfig } from './runtime-config';

@Injectable({ providedIn: 'root' })
export class RuntimeConfigService {
  private title = inject(Title);
  private _config: RuntimeConfig = {
    appName: environment.appName,
    apiUrl: environment.apiUrl,
  };

  get config(): RuntimeConfig {
    return this._config;
  }

  /**
   * Loads runtime configuration from the hosting server.
   * Expected endpoint: GET /app-config
   * The app does not render before this ends, so a backend that never answers must not block it.
   */
  async load(): Promise<void> {
    try {
      const res = await fetch('/app-config', {
        method: 'GET',
        cache: 'no-store',
        headers: { Accept: 'application/json' },
        signal: AbortSignal.timeout(5000),
      });

      if (!res.ok) {
        // Keep environment fallback if endpoint not available.
        return;
      }

      const json = (await res.json()) as Partial<RuntimeConfig> | null;
      if (json?.apiUrl && typeof json.apiUrl === 'string') {
        this._config = {
          appName: json.appName || environment.appName,
          apiUrl: json.apiUrl,
          environment: json.environment,
          timestampUtc: json.timestampUtc,
        };
      }
    } catch {
      // Keep environment fallback on network failures.
    } finally {
      this.title.setTitle(this._config.appName);
    }
  }
}
