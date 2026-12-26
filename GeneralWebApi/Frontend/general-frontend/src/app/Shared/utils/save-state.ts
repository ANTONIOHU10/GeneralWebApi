// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/utils/save-state.ts
import { DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { TranslationService } from '@core/services/translation.service';
import { NotificationService } from '../services/notification.service';

/**
 * Sends the values of a form and tells the user how it ended.
 * Create it in a field of a component.
 */
export class SaveState {
  private destroyRef = inject(DestroyRef);
  private notificationService = inject(NotificationService);
  private translationService = inject(TranslationService);

  readonly saving = signal(false);

  /** @param name what is saved, shown in the notification */
  save<T>(
    request: Observable<T>,
    name: string,
    saved: (result: T) => void
  ): void {
    if (this.saving()) return;
    this.saving.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        this.saving.set(false);
        this.notificationService.success(
          this.translationService.translate('common.saved'),
          name,
          { duration: 3000 }
        );
        saved(result);
      },
      error: error => {
        this.saving.set(false);
        this.notificationService.error(
          this.translationService.translate('common.saveFailed'),
          error.message || name,
          { duration: 5000 }
        );
      },
    });
  }
}
