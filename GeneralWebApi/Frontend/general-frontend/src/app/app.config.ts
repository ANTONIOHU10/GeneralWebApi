import {
  APP_INITIALIZER,
  ApplicationConfig,
  provideZoneChangeDetection,
  inject,
} from '@angular/core';
import {
  PreloadAllModules,
  provideRouter,
  withNavigationErrorHandler,
  withPreloading,
} from '@angular/router';

import { routes } from './app.routes';

//import angular material
import { provideAnimationsAsync } from '@angular/platform-browser/animations/async';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

//import ngrx
import { provideStore } from '@ngrx/store';
import { provideStoreDevtools } from '@ngrx/store-devtools';
import { handlePageLoadError } from '@core/utils/page-load-error';
import { authInterceptor } from '@core/interceptors/auth.interceptor';
import { httpErrorInterceptor } from '@core/interceptors/http-error.interceptor';
import { RuntimeConfigService } from '@core/config/runtime-config.service';

export const appConfig: ApplicationConfig = {
  // global dependencies injection for app.component.ts
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(
      routes,
      // The other pages are downloaded in the background after the first one is shown
      withPreloading(PreloadAllModules),
      withNavigationErrorHandler(handlePageLoadError)
    ),
    //provide angular material for ng 19

    // provide animations for angular material, async loading
    provideAnimationsAsync(),

    // provide http client for angular + interceptor
    provideHttpClient(
      // Errors travel from last to first: authInterceptor must see the 401 status
      // before httpErrorInterceptor turns the response into a plain Error
      withInterceptors([httpErrorInterceptor, authInterceptor])
    ),

    //ngrx for Ng19
    // The state of the pages is added in private.routes.ts
    provideStore(),
    provideStoreDevtools({
      maxAge: 25,
      logOnly: false,
      autoPause: true,
      trace: true,
      traceLimit: 75,
    }),

    // Load runtime config before app bootstrap (e.g. API base URL).
    {
      provide: APP_INITIALIZER,
      multi: true,
      useFactory: () => {
        const runtimeConfig = inject(RuntimeConfigService);
        return () => runtimeConfig.load();
      },
    },
  ],
};
