// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/detail-state.ts
import {
  DestroyRef,
  Signal,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { Observable, Subscription } from 'rxjs';

/**
 * The item of a detail panel: loaded again each time its id changes.
 * Create it in a field of the panel component.
 */
export class DetailState<T> {
  private request?: Subscription;

  readonly item = signal<T | null>(null);
  readonly error = signal<string | null>(null);
  readonly loading = computed(() => this.item() === null);
  readonly editing = signal(false);

  constructor(
    private config: {
      /** null while the panel is closed */
      id: Signal<string | null>;
      find: (id: string) => Observable<T>;
      startWithEdit?: Signal<boolean>;
      canEdit?: (item: T) => boolean;
    }
  ) {
    effect(() => {
      config.id();
      untracked(() => {
        this.item.set(null);
        this.editing.set(false);
        this.load(config.startWithEdit?.());
      });
    });
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  load(edit = false): void {
    this.request?.unsubscribe();
    this.error.set(null);
    const id = this.config.id();
    if (id === null) return;

    this.request = this.config.find(id).subscribe({
      next: item => {
        this.item.set(item);
        if (edit) this.editing.set(this.config.canEdit?.(item) ?? false);
      },
      error: error => this.error.set(error.message || `#${id}`),
    });
  }
}
