import { Provider } from '@angular/core';
import { of } from 'rxjs';
import { TranslationService } from '@core/services/translation.service';

/** Shows the keys, with their values: "form.errors.min(value=5)" */
export function translateToKey(
  key: string,
  params?: Record<string, string | number>
): string {
  const values = Object.entries(params ?? {}).map(([k, v]) => `${k}=${v}`);
  return values.length ? `${key}(${values.join(', ')})` : key;
}

export function provideTranslationKeys(): Provider {
  return {
    provide: TranslationService,
    useValue: {
      translate: translateToKey,
      getTranslationsLoaded$: () => of(true),
    },
  };
}
