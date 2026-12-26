// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/detail-panel.ts
import { inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';

/**
 * The panel of one item beside a list. The item is in the URL, for example
 * ?positionId=5: it can be linked, and the back button closes the panel.
 * Create it in a field of the list component.
 */
export class DetailPanel {
  private route = inject(ActivatedRoute);
  private router = inject(Router);

  /** Id of the open item, null when the panel is closed */
  readonly openId = signal<string | null>(null);
  readonly startWithEdit = signal(false);

  constructor(private param: string) {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe(params => {
      // Back and forward show the details again, not the form
      const navigation = this.router.getCurrentNavigation();
      this.startWithEdit.set(
        navigation?.trigger === 'imperative' &&
          !!navigation.extras.state?.['edit']
      );
      this.openId.set(params.get(param));
    });
  }

  open(id: string | number, edit = false): void {
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { [this.param]: id },
      state: { edit },
    });
  }

  close(): void {
    if (this.openId() !== null) {
      this.router.navigate([], { relativeTo: this.route, replaceUrl: true });
    }
  }
}
