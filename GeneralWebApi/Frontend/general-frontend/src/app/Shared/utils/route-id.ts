// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/route-id.ts
import { Signal, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';

/**
 * Id of the item of a page such as /private/contracts/5, and whether the link
 * asked for its form (state: { edit: true }). Use it in a field of the page.
 */
export function createRouteId(): {
  id: Signal<string | null>;
  startWithEdit: Signal<boolean>;
} {
  const router = inject(Router);
  const id = signal<string | null>(null);
  const startWithEdit = signal(false);

  inject(ActivatedRoute)
    .params.pipe(takeUntilDestroyed())
    .subscribe(params => {
      // Back and forward show the page again, not the form
      const navigation = router.getCurrentNavigation();
      startWithEdit.set(
        navigation?.trigger === 'imperative' &&
          !!navigation.extras.state?.['edit']
      );
      id.set(params['id']);
    });

  return { id, startWithEdit };
}
