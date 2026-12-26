// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/translator.ts
import { inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { filter, map } from 'rxjs/operators';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';

export type Translator = (
  key: string,
  params?: Record<string, string | number>
) => string;

/**
 * Translate inside a computed(): it is evaluated again when the texts are
 * loaded and when the language changes. Create it in a field of a component.
 */
export function createTranslator(): Translator {
  const translationService = inject(TranslationService);
  const localeService = inject(LocaleService);
  const language = toSignal(
    translationService.getTranslationsLoaded$().pipe(
      filter(loaded => loaded),
      map(() => localeService.getCurrentLanguage())
    )
  );
  return (key, params) =>
    language() ? translationService.translate(key, params) : '';
}
