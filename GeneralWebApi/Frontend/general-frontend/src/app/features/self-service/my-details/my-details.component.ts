// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/self-service/my-details/my-details.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs/operators';
import {
  BadgeVariant,
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseEmptyComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  ContactChange,
  ContactChangeService,
  ContactChangeStatus,
  ContactDetails,
  MyContactChanges,
} from '@core/services/contact-change.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { formatAddress } from '../contact-details';
import { ContactFormComponent } from './contact-form.component';

const STATUS_VARIANTS: Record<ContactChangeStatus, BadgeVariant> = {
  Pending: 'warning',
  Approved: 'success',
  Rejected: 'danger',
  Withdrawn: 'secondary',
};

/**
 * Phone number and address of the current user, and the requests to change them
 */
@Component({
  selector: 'app-my-details',
  standalone: true,
  imports: [
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseEmptyComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    ContactFormComponent,
    TranslatePipe,
  ],
  templateUrl: './my-details.component.html',
  styleUrls: ['./my-details.component.scss'],
})
export class MyDetailsComponent {
  private contactChangeService = inject(ContactChangeService);
  private dialogService = inject(DialogService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  readonly state = new SaveState();
  readonly formatAddress = formatAddress;
  readonly variants = STATUS_VARIANTS;

  view = signal<'details' | 'form'>('details');
  details = signal<MyContactChanges | null>(null);
  error = signal<string | null>(null);

  /** Only one can be open at a time */
  pending = computed(() =>
    this.details()?.requests.some(({ status }) => status === 'Pending')
  );

  constructor() {
    this.load();
  }

  load(): void {
    this.error.set(null);
    this.contactChangeService
      .getMine()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: details => this.details.set(details),
        error: error =>
          this.error.set(error.message || this.t('selfService.loadFailed')),
      });
  }

  onSave(wanted: ContactDetails): void {
    this.state.save(
      this.contactChangeService.create(wanted),
      this.t('selfService.sent'),
      () => {
        this.view.set('details');
        this.load();
      }
    );
  }

  onWithdraw(request: ContactChange): void {
    this.dialogService
      .confirm({
        title: this.t('leave.withdraw'),
        message: this.t('selfService.withdrawMessage'),
        confirmText: this.t('leave.withdraw'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'undo',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.state.save(
          this.contactChangeService.withdraw(request.id),
          this.t('leave.statuses.Withdrawn'),
          () => this.load()
        )
      );
  }

  formatDate(date: string): string {
    return this.localeService.formatDay(asUtc(date));
  }
}
