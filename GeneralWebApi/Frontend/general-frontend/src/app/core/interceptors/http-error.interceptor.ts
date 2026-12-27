import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { Injector, inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import {
  BACKGROUND_REQUEST,
  ConnectionError,
  ConnectionService,
} from '@core/services/connection.service';
import { TranslationService } from '@core/services/translation.service';
import { ApiError } from '@core/utils/api-error';

export const httpErrorInterceptor: HttpInterceptorFn = (req, next) => {
  const connectionService = inject(ConnectionService);
  // TranslationService sends a request while it is being created, so get it only when needed
  const injector = inject(Injector);

  return next(req).pipe(
    catchError((error: HttpErrorResponse | ConnectionError) => {
      if (
        error instanceof ConnectionError ||
        connectionService.isUnreachable(
          error.status,
          error.headers?.get('content-type')
        )
      ) {
        // A page without data is useless, but a failed save must not discard the user's input
        if (req.method === 'GET' && !req.context.get(BACKGROUND_REQUEST)) {
          connectionService.showErrorPage();
        }
        return throwError(
          () =>
            new ConnectionError(
              injector
                .get(TranslationService)
                .translate('serviceUnavailable.requestFailed')
            )
        );
      }

      console.log('🔴 HTTP Interceptor caught error:', {
        status: error.status,
        statusText: error.statusText,
        errorBody: error.error,
        url: error.url,
      });

      let message = 'Request error';

      // Extract error message from various formats
      // Priority: message (detailed) > error (title) > validation errors > statusText
      // Backend follows consistent format: error = short title, message = detailed errors
      // After backend update: message defaults to error value if not explicitly provided
      if (error?.error) {
        // Priority 1: Check for ApiResponse message format (detailed error information)
        // Backend now consistently puts detailed errors in message field
        // If message is the old default "Operation failed", fallback to error field
        if (error.error.message && error.error.message.trim()) {
          const messageValue = error.error.message.trim();
          // Check if message is the old default value, use error field instead
          if (
            messageValue === 'Operation failed' &&
            error.error.error &&
            error.error.error.trim()
          ) {
            message = error.error.error.trim();
            console.log('✅ Message is default, using error field:', message);
          } else {
            message = messageValue;
            console.log(
              '✅ Extracted from error.error.message (priority - detailed):',
              message
            );
          }
        }
        // Priority 2: Check for ASP.NET Core validation errors
        else if (error.error.errors && typeof error.error.errors === 'object') {
          const validationErrors = Object.entries(error.error.errors)
            .map(([field, messages]) => {
              const msgArray = Array.isArray(messages) ? messages : [messages];
              return `${field}: ${msgArray.join(', ')}`;
            })
            .join('; ');
          message = validationErrors;
          console.log('✅ Extracted validation errors:', message);
        }
        // Priority 3: Check for ApiResponse error format (short title/type)
        // Use error field as fallback if message is not available
        else if (error.error.error && error.error.error.trim()) {
          message = error.error.error.trim();
          console.log(
            '✅ Extracted from error.error.error (fallback - title):',
            message
          );
        }
        // Fallback to statusText
        else if (error.statusText) {
          message = error.statusText;
          console.log('✅ Using statusText:', message);
        }
      }

      console.log('📤 HTTP Interceptor throwing error with message:', message);
      return throwError(() => new ApiError(message, error.status));
    })
  );
};
