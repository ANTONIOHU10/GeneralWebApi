// Path: GeneralWebApi/Frontend/general-frontend/src/app/core/services/base-http.service.ts
import { Injectable, inject } from '@angular/core';
import {
  HttpClient,
  HttpContext,
  HttpParams,
  HttpHeaders,
} from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { map, catchError } from 'rxjs/operators';
import { environment } from '@environments/environment';
import { ApiResponse } from 'app/contracts/common/api-response';
import { RuntimeConfigService } from '@core/config/runtime-config.service';
import { ConnectionError } from '@core/services/connection.service';
import { ApiError } from '@core/utils/api-error';

/**
 * Base HTTP Service - Provides common HTTP operations with unified response handling
 *
 * Features:
 * - Automatic ApiResponse unwrapping
 * - Unified error handling
 * - Query parameter building
 * - Type-safe requests
 *
 * Usage:
 * ```typescript
 * @Injectable({ providedIn: 'root' })
 * export class MyService extends BaseHttpService {
 *   private get endpoint(): string {
 *     return this.apiUrl('/my-resource');
 *   }
 *
 *   getItems(): Observable<Item[]> {
 *     return this.get<Item[]>(this.endpoint);
 *   }
 *
 *   getItemById(id: string): Observable<Item> {
 *     return this.get<Item>(`${this.endpoint}/${id}`);
 *   }
 *
 *   createItem(item: Item): Observable<Item> {
 *     return this.post<Item>(this.endpoint, item);
 *   }
 * }
 * ```
 */
@Injectable({
  providedIn: 'root',
})
export class BaseHttpService {
  protected http = inject(HttpClient);
  private readonly runtimeConfig = inject(RuntimeConfigService);

  protected get apiBaseUrl(): string {
    return this.runtimeConfig.config.apiUrl || environment.apiUrl;
  }

  /**
   * Build query parameters from object
   * Automatically filters out null, undefined, and empty string values
   * Supports array values
   */
  protected buildQueryParams(params: Record<string, unknown>): HttpParams {
    let httpParams = new HttpParams();

    Object.keys(params).forEach(key => {
      const value = params[key];
      if (value !== null && value !== undefined && value !== '') {
        if (Array.isArray(value)) {
          value.forEach(item => {
            httpParams = httpParams.append(key, item.toString());
          });
        } else {
          httpParams = httpParams.set(key, value.toString());
        }
      }
    });

    return httpParams;
  }

  /**
   * Extract data from ApiResponse
   * Validates response.success and throws error if not successful
   * Throws error if data is undefined
   */
  protected extractData<T>(): (
    source: Observable<ApiResponse<T>>
  ) => Observable<T> {
    return map((response: ApiResponse<T>) => {
      if (!response.success) {
        throw new Error(response.message || response.error || 'Request failed');
      }
      // For void type, data can be undefined - that's expected
      if (response.data === undefined || response.data === null) {
        // If the message indicates success, return undefined for void type
        if (
          response.message &&
          response.message.toLowerCase().includes('successfully')
        ) {
          return undefined as T;
        }
        throw new Error(response.message || 'Response data is missing');
      }
      return response.data;
    });
  }

  /**
   * Handle errors uniformly
   * Note: HTTP interceptor already extracts error messages from HttpErrorResponse
   */
  protected handleError(defaultMessage = 'An error occurred') {
    return catchError((error: unknown) => {
      // Keep the type, callers need to recognize connection failures and statuses
      if (error instanceof ConnectionError || error instanceof ApiError) {
        return throwError(() => error) as Observable<never>;
      }
      // HTTP interceptor already extracted the message
      // Just get the message from the Error object
      const message = (error as Error)?.message || defaultMessage;
      return throwError(() => new Error(message)) as Observable<never>;
    });
  }

  /**
   * Build full URL from endpoint
   * If endpoint starts with http:// or https://, use it as-is
   * Otherwise, combine with the current (runtime) API base URL
   */
  protected buildUrl(endpoint: string): string {
    if (endpoint.startsWith('http://') || endpoint.startsWith('https://')) {
      return endpoint;
    }
    // Remove leading slash from endpoint if baseUrl already ends with slash
    const cleanEndpoint = endpoint.startsWith('/') ? endpoint : `/${endpoint}`;
    // Remove trailing slash from baseUrl
    const baseUrl = this.apiBaseUrl;
    const cleanBaseUrl = baseUrl.endsWith('/') ? baseUrl.slice(0, -1) : baseUrl;

    // Avoid double-prefix when endpoint is already rooted at the (relative) API base URL.
    // Example: baseUrl "/api/v1" + endpoint "/api/v1/auth/login" should not become "/api/v1/api/v1/auth/login".
    if (cleanBaseUrl.startsWith('/')) {
      if (
        cleanEndpoint === cleanBaseUrl ||
        cleanEndpoint.startsWith(`${cleanBaseUrl}/`)
      ) {
        return cleanEndpoint;
      }
    }
    return `${cleanBaseUrl}${cleanEndpoint}`;
  }

  /**
   * Builds a URL against the API base URL returned by runtime configuration.
   * Use this instead of caching `${this.apiBaseUrl}/...` in fields, because runtime
   * config can load after services are instantiated.
   */
  protected apiUrl(path: string): string {
    return this.buildUrl(path);
  }

  /**
   * GET request with automatic ApiResponse unwrapping
   *
   * @param endpoint - API endpoint (relative to baseUrl or full URL)
   * @param params - Query parameters object
   * @param options - Request options
   * @param options.extractData - Whether to extract data from ApiResponse (default: true)
   * @param options.context - Context passed to the interceptors
   * @returns Observable with extracted data or full ApiResponse
   */
  protected get<T>(
    endpoint: string,
    params?: Record<string, unknown>,
    options?: { extractData?: boolean; context?: HttpContext }
  ): Observable<T> {
    const httpParams = params ? this.buildQueryParams(params) : undefined;
    const extract = options?.extractData !== false; // Default to true
    const url = this.buildUrl(endpoint);

    if (extract) {
      // When extracting, expect ApiResponse<T> format
      const request$: Observable<ApiResponse<T>> = this.http.get<
        ApiResponse<T>
      >(url, {
        params: httpParams,
        context: options?.context,
      });
      return request$.pipe(
        this.extractData<T>(),
        this.handleError('Failed to fetch data')
      ) as Observable<T>;
    }

    // When not extracting, expect direct T format (not wrapped in ApiResponse)
    const request$: Observable<T> = this.http.get<T>(url, {
      params: httpParams,
      context: options?.context,
    });
    return request$.pipe(
      this.handleError('Failed to fetch data')
    ) as Observable<T>;
  }

  /**
   * POST request with automatic ApiResponse unwrapping
   *
   * @param endpoint - API endpoint
   * @param body - Request body
   * @param options - Request options
   * @param options.extractData - Whether to extract data from ApiResponse (default: true)
   * @param options.headers - Custom HTTP headers
   * @returns Observable with extracted data or full ApiResponse
   */
  protected post<T>(
    endpoint: string,
    body: unknown,
    options?: { extractData?: boolean; headers?: HttpHeaders }
  ): Observable<T> {
    const extract = options?.extractData !== false; // Default to true
    const url = this.buildUrl(endpoint);

    if (extract) {
      // When extracting, expect ApiResponse<T> format
      const request$: Observable<ApiResponse<T>> = this.http.post<
        ApiResponse<T>
      >(url, body, {
        headers: options?.headers,
      });
      return request$.pipe(
        this.extractData<T>(),
        this.handleError('Failed to create resource')
      ) as Observable<T>;
    }

    // When not extracting, expect direct T format (not wrapped in ApiResponse)
    const request$: Observable<T> = this.http.post<T>(url, body, {
      headers: options?.headers,
    });
    return request$.pipe(
      this.handleError('Failed to create resource')
    ) as Observable<T>;
  }

  /**
   * PUT request with automatic ApiResponse unwrapping
   *
   * @param endpoint - API endpoint
   * @param body - Request body
   * @param options - Request options
   * @param options.extractData - Whether to extract data from ApiResponse (default: true)
   * @param options.headers - Custom HTTP headers
   * @returns Observable with extracted data or full ApiResponse
   */
  protected put<T>(
    endpoint: string,
    body: unknown,
    options?: { extractData?: boolean; headers?: HttpHeaders }
  ): Observable<T> {
    const extract = options?.extractData !== false; // Default to true
    const url = this.buildUrl(endpoint);

    const request$: Observable<ApiResponse<T>> = this.http.put<ApiResponse<T>>(
      url,
      body,
      {
        headers: options?.headers,
      }
    );

    if (extract) {
      return request$.pipe(
        this.extractData<T>(),
        this.handleError('Failed to update resource')
      ) as Observable<T>;
    }

    return request$.pipe(
      this.handleError('Failed to update resource')
    ) as Observable<T>;
  }

  /**
   * DELETE request with automatic ApiResponse unwrapping
   *
   * @param endpoint - API endpoint
   * @param options - Request options
   * @param options.extractData - Whether to extract data from ApiResponse (default: true)
   * @returns Observable with extracted data or full ApiResponse
   */
  protected delete<T = void>(
    endpoint: string,
    options?: { extractData?: boolean }
  ): Observable<T> {
    const extract = options?.extractData !== false; // Default to true
    const url = this.buildUrl(endpoint);

    const request$: Observable<ApiResponse<T>> =
      this.http.delete<ApiResponse<T>>(url);

    if (extract) {
      return request$.pipe(
        this.extractData<T>(),
        this.handleError('Failed to delete resource')
      ) as Observable<T>;
    }

    return request$.pipe(
      this.handleError('Failed to delete resource')
    ) as Observable<T>;
  }

  /**
   * PATCH request with automatic ApiResponse unwrapping
   *
   * @param endpoint - API endpoint
   * @param body - Request body
   * @param options - Request options
   * @param options.extractData - Whether to extract data from ApiResponse (default: true)
   * @param options.headers - Custom HTTP headers
   * @returns Observable with extracted data or full ApiResponse
   */
  protected patch<T>(
    endpoint: string,
    body: unknown,
    options?: { extractData?: boolean; headers?: HttpHeaders }
  ): Observable<T> {
    const extract = options?.extractData !== false; // Default to true
    const url = this.buildUrl(endpoint);

    const request$: Observable<ApiResponse<T>> = this.http.patch<
      ApiResponse<T>
    >(url, body, {
      headers: options?.headers,
    });

    if (extract) {
      return request$.pipe(
        this.extractData<T>(),
        this.handleError('Failed to update resource')
      ) as Observable<T>;
    }

    return request$.pipe(
      this.handleError('Failed to update resource')
    ) as Observable<T>;
  }
}
