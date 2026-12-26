// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/filter-options.ts
import { WritableSignal } from '@angular/core';
import { Observable, of } from 'rxjs';
import { catchError, debounceTime, switchMap, takeUntil } from 'rxjs/operators';
import { SelectOption } from '../components/base';

/**
 * Load the options of a filter for the text typed in it. For lists that are
 * too long to load at once, such as departments and positions.
 */
export function loadFilterOptions(config: {
  search$: Observable<string>;
  find: (searchTerm: string) => Observable<SelectOption[]>;
  allLabel: () => string;
  options: WritableSignal<SelectOption[]>;
  selectedId: () => number | null;
  destroy$: Observable<void>;
}): void {
  config.search$
    .pipe(
      debounceTime(200),
      switchMap(searchTerm =>
        config.find(searchTerm).pipe(catchError(() => of([] as SelectOption[])))
      ),
      takeUntil(config.destroy$)
    )
    .subscribe(found => {
      // Keep the selected option, so that its name can still be shown
      const selected = config
        .options()
        .filter(
          ({ value }) =>
            value !== null &&
            value === config.selectedId() &&
            !found.some(option => option.value === value)
        );
      config.options.set([
        { value: null, label: config.allLabel() },
        ...selected,
        ...found,
      ]);
    });
}
