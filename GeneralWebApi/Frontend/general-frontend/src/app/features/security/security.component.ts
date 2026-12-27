// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/security/security.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { Observable } from 'rxjs';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
} from '../../Shared/components/base';
import { NotificationService } from '../../Shared/services/notification.service';
import { UtilityService } from '../../Shared/services/utility.service';
import { createTranslator } from '../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LocaleService } from '@core/services/locale.service';
import {
  TwoFactorService,
  TwoFactorSetup,
  TwoFactorStatus,
} from '@core/services/two-factor.service';
import { ApiError } from '@core/utils/api-error';
import { asUtc } from '@core/utils/date.util';

/** What the user is asked for: the password, or a code for one of the actions */
type Step = 'password' | 'enable' | 'renew' | 'disable';

/**
 * Turns two-factor authentication of the current user on and off
 */
@Component({
  selector: 'app-security',
  standalone: true,
  imports: [
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    // Without it (ngSubmit) does nothing and the browser reloads the page
    FormsModule,
    ReactiveFormsModule,
    TranslatePipe,
  ],
  templateUrl: './security.component.html',
  styleUrl: './security.component.scss',
})
export class SecurityComponent {
  private twoFactorService = inject(TwoFactorService);
  private notificationService = inject(NotificationService);
  private utilityService = inject(UtilityService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  status = signal<TwoFactorStatus | null>(null);
  loadError = signal<string | null>(null);

  step = signal<Step | null>(null);
  setup = signal<TwoFactorSetup | null>(null);
  /** New recovery codes, shown only once */
  codes = signal<string[] | null>(null);

  value = new FormControl('', { nonNullable: true });
  sending = signal(false);
  error = signal('');

  /** In groups of four, easier to type */
  secret = computed(() =>
    (this.setup()?.secret.match(/.{1,4}/g) ?? []).join(' ')
  );
  enabledSince = computed(() => {
    const date = this.status()?.enabledAt;
    return date ? this.localeService.formatLongDay(asUtc(date)) : '';
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.loadError.set(null);
    this.twoFactorService
      .getStatus()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: status => this.status.set(status),
        error: (error: Error) => this.loadError.set(error.message),
      });
  }

  open(step: Step | null): void {
    this.step.set(step);
    if (step !== 'enable') this.setup.set(null);
    this.value.reset();
    this.error.set('');
    if (step) {
      setTimeout(() => document.getElementById('security-value')?.focus());
    }
  }

  submit(): void {
    // Spaces can belong to a password, codes are cleaned by the API
    const value = this.value.value;
    if (!value.trim()) return;
    switch (this.step()) {
      case 'password':
        this.send(this.twoFactorService.startSetup(value), setup => {
          this.setup.set(setup);
          this.open('enable');
        });
        break;
      case 'enable':
        this.send(this.twoFactorService.enable(value), codes =>
          this.showCodes(codes)
        );
        break;
      case 'renew':
        this.send(this.twoFactorService.renewRecoveryCodes(value), codes =>
          this.showCodes(codes)
        );
        break;
      case 'disable':
        this.send(this.twoFactorService.disable(value), () => {
          this.open(null);
          this.load();
          this.notificationService.success(
            this.t('common.saved'),
            this.t('security.turnedOff')
          );
        });
        break;
    }
  }

  async copyCodes(): Promise<void> {
    if (await this.utilityService.copyToClipboard(this.codes()!.join('\n'))) {
      this.notificationService.success(
        this.t('security.recovery.copied'),
        this.t('security.recovery.title'),
        { duration: 3000 }
      );
    }
  }

  downloadCodes(): void {
    this.utilityService.downloadFile(
      this.codes()!.join('\r\n'),
      'accordo-recovery-codes.txt'
    );
  }

  closeCodes(): void {
    this.codes.set(null);
    this.load();
  }

  private showCodes(codes: string[]): void {
    this.open(null);
    this.codes.set(codes);
  }

  private send<T>(request: Observable<T>, done: (result: T) => void): void {
    if (this.sending()) return;
    this.sending.set(true);
    this.error.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => {
        this.sending.set(false);
        done(result);
      },
      error: (error: Error) => {
        this.sending.set(false);
        const status = error instanceof ApiError ? error.status : 0;
        if (status === 429) {
          this.error.set(this.t('security.errors.locked'));
        } else if (status === 400) {
          this.error.set(
            this.t(
              this.step() === 'password'
                ? 'security.errors.password'
                : 'security.errors.code'
            )
          );
        } else {
          this.error.set(error.message);
        }
      },
    });
  }
}
