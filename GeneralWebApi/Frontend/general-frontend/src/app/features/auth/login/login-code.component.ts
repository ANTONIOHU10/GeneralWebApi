// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/auth/login/login-code.component.ts
import { Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { AuthService } from '@core/services/auth.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { ApiError } from '@core/utils/api-error';
import {
  BaseButtonComponent,
  BaseInputComponent,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';

/**
 * Second step of the login with two-factor authentication
 */
@Component({
  selector: 'app-login-code',
  standalone: true,
  imports: [
    BaseButtonComponent,
    BaseInputComponent,
    // Without it (ngSubmit) does nothing and the browser reloads the page
    FormsModule,
    ReactiveFormsModule,
    TranslatePipe,
  ],
  template: `
    <form class="column" (ngSubmit)="submit()">
      <h1>{{ 'security.login.title' | translate }}</h1>
      <p class="description">{{ 'security.login.description' | translate }}</p>
      <app-base-input
        [formControl]="code"
        size="large"
        [label]="'security.code' | translate"
        [hint]="'security.login.hint' | translate"
        [error]="error()"
        [required]="true"
        autocomplete="one-time-code"
        inputId="login-code"
      ></app-base-input>
      <app-base-button
        class="wide"
        type="submit"
        size="large"
        [text]="'login.signIn' | translate"
        [loading]="loading()"
        [disabled]="loading()"
      ></app-base-button>
      <app-base-button
        class="wide"
        size="large"
        variant="outline"
        [text]="'common.back' | translate"
        (buttonClick)="cancelled.emit()"
      ></app-base-button>
    </form>
  `,
  styleUrl: './login-code.component.scss',
})
export class LoginCodeComponent {
  private authService = inject(AuthService);
  private t = createTranslator();

  /** Proves that the password was correct */
  twoFactorToken = input.required<string>();
  rememberMe = input(false);

  signedIn = output<void>();
  /** The user goes back, or took too long and must enter the password again */
  cancelled = output<void>();
  expired = output<void>();

  code = new FormControl('', { nonNullable: true });
  loading = signal(false);
  error = signal('');

  constructor() {
    setTimeout(() => document.getElementById('login-code')?.focus());
  }

  submit(): void {
    const code = this.code.value.trim();
    if (!code || this.loading()) return;
    this.error.set('');
    this.loading.set(true);
    this.authService
      .loginWithCode(
        { twoFactorToken: this.twoFactorToken(), code },
        this.rememberMe()
      )
      .subscribe({
        next: () => {
          this.loading.set(false);
          this.signedIn.emit();
        },
        error: (error: Error) => {
          this.loading.set(false);
          const status = error instanceof ApiError ? error.status : 0;
          if (status === 401) {
            this.expired.emit();
          } else {
            this.error.set(
              status === 400
                ? this.t('security.errors.code')
                : status === 429
                  ? this.t('security.errors.locked')
                  : error.message
            );
          }
        },
      });
  }
}
