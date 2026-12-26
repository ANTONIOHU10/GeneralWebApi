// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/auth/forgot-password/forgot-password.component.ts
import { Component, inject, signal, OnInit } from '@angular/core';
import {
  ReactiveFormsModule,
  FormBuilder,
  FormGroup,
  Validators,
} from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { NotificationService } from '../../../Shared/services/notification.service';
import { TranslationService } from '@core/services/translation.service';
import {
  BaseInputComponent,
  BaseButtonComponent,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { HeaderBrandComponent } from '../../../Shared/components/header/components/header-brand/header-brand.component';

@Component({
  selector: 'app-forgot-password',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    HeaderBrandComponent,
    BaseInputComponent,
    BaseButtonComponent,
    TranslatePipe,
  ],
  templateUrl: './forgot-password.component.html',
  styleUrl: './forgot-password.component.scss',
})
export class ForgotPasswordComponent implements OnInit {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private notificationService = inject(NotificationService);
  private translationService = inject(TranslationService);

  // Form group
  forgotPasswordForm!: FormGroup;

  // Loading state
  loading = signal(false);

  // Success state
  emailSent = signal(false);

  ngOnInit(): void {
    this.initializeForm();
  }

  /**
   * Initialize forgot password form with validators
   */
  private initializeForm(): void {
    this.forgotPasswordForm = this.fb.group({
      email: ['', [Validators.required, Validators.email]],
    });
  }

  /**
   * Handle form submission
   */
  onSubmit(): void {
    if (this.forgotPasswordForm.invalid) {
      this.forgotPasswordForm.markAllAsTouched();
      return;
    }

    const email = (this.forgotPasswordForm.value.email as string)?.trim() || '';

    if (!email) {
      this.notificationService.error(
        this.translationService.translate('auth.forgotPassword.error'),
        this.translationService.translate(
          'auth.forgotPassword.pleaseEnterEmail'
        )
      );
      return;
    }

    this.loading.set(true);

    this.auth.forgotPassword({ email }).subscribe({
      next: data => {
        this.emailSent.set(true);
        this.notificationService.success(
          this.translationService.translate('auth.forgotPassword.success'),
          data.message ||
            this.translationService.translate('auth.forgotPassword.checkEmail')
        );
        this.loading.set(false);
      },
      error: () => {
        // Still show success message to prevent user enumeration
        this.emailSent.set(true);
        this.notificationService.success(
          this.translationService.translate('auth.forgotPassword.success'),
          this.translationService.translate('auth.forgotPassword.checkEmail')
        );
        this.loading.set(false);
      },
    });
  }

  getEmailError(): string {
    return this.forgotPasswordForm.invalid &&
      this.forgotPasswordForm.get('email')?.touched
      ? this.translationService.translate('form.errors.email')
      : '';
  }
}
