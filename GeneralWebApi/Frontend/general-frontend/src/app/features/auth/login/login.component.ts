// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/auth/login/login.component.ts
import { Component, inject, signal, OnInit } from '@angular/core';
import {
  ReactiveFormsModule,
  FormBuilder,
  FormGroup,
  Validators,
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { AuthService } from '@core/services/auth.service';
import { TokenService } from '@core/services/token.service';
import {
  ConnectionError,
  ConnectionService,
} from '@core/services/connection.service';
import { NotificationService } from '../../../Shared/services/notification.service';
import { TranslationService } from '@core/services/translation.service';
import { ThemeService } from '@core/services/theme.service';
import { firstValueFrom } from 'rxjs';
import {
  BaseInputComponent,
  BaseButtonComponent,
  BaseCheckboxComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
} from '../../../Shared/components/base';
import { HeaderBrandComponent } from '../../../Shared/components/header/components/header-brand/header-brand.component';
import { LoginCodeComponent } from './login-code.component';
import { TranslatePipe } from '@core/pipes/translate.pipe';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    BaseInputComponent,
    BaseButtonComponent,
    BaseCheckboxComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    HeaderBrandComponent,
    LoginCodeComponent,
    TranslatePipe,
  ],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent implements OnInit {
  private fb = inject(FormBuilder);
  private auth = inject(AuthService);
  private router = inject(Router);
  private notificationService = inject(NotificationService);
  private translationService = inject(TranslationService);
  private tokenService = inject(TokenService);
  private connectionService = inject(ConnectionService);
  private themeService = inject(ThemeService);

  // Form group
  loginForm!: FormGroup;

  // Loading state
  loading = signal(false);

  // Set while the code of the second step is missing
  twoFactorToken = signal<string | null>(null);

  // Theme state
  isDarkMode = this.themeService.isDarkMode;

  ngOnInit(): void {
    this.initializeForm();
    // Attempt auto-login if user has valid refresh token
    this.attemptAutoLogin();
  }

  /**
   * Toggle between light and dark theme
   */
  toggleTheme(): void {
    this.themeService.toggleDarkMode();
  }

  /**
   * Initialize login form with validators
   */
  private initializeForm(): void {
    // Check if there's a remembered username
    const rememberedUsername = this.tokenService.getRememberedUsername();
    const rememberMe = this.tokenService.getRememberMe();

    this.loginForm = this.fb.group({
      username: [rememberedUsername || '', [Validators.required]],
      password: ['', [Validators.required]],
      rememberMe: [rememberMe],
    });
  }

  /**
   * Handle form submission
   */
  onSubmit(): void {
    // Mark all fields as touched to show validation errors
    if (this.loginForm.invalid) {
      this.loginForm.markAllAsTouched();
      return;
    }

    const formValue = this.loginForm.value;
    const username = (formValue.username as string)?.trim() || '';
    const password = (formValue.password as string)?.trim() || '';

    if (!username || !password) {
      this.notificationService.error(
        this.translationService.translate('auth.loginFailed'),
        this.translationService.translate('auth.errors.validationError')
      );
      return;
    }

    this.loading.set(true);

    const rememberMe = formValue.rememberMe || false;

    this.auth.login({ username, password, rememberMe }).subscribe({
      next: data => {
        this.loading.set(false);
        if (data.twoFactorToken) {
          this.loginForm.controls['password'].reset();
          this.twoFactorToken.set(data.twoFactorToken);
        } else {
          this.onSignedIn();
        }
      },
      error: (err: unknown) => {
        const errorMessage = this.translateErrorMessage(err);
        this.notificationService.error(
          this.translationService.translate('auth.loginFailed'),
          errorMessage
        );
        this.loading.set(false);
      },
    });
  }

  /**
   * Open the application after a successful login
   */
  onSignedIn(): void {
    // Save or clear remembered username based on rememberMe
    if (this.loginForm.value.rememberMe) {
      this.tokenService.setRememberedUsername(
        this.loginForm.value.username.trim()
      );
    } else {
      this.tokenService.clearRememberedUsername();
    }

    this.router
      .navigate(['/private/employees'])
      .then(success => {
        if (!success) {
          this.notificationService.error(
            this.translationService.translate('auth.loginFailed'),
            this.translationService.translate('auth.errors.navigationError')
          );
        }
      })
      .catch(err => {
        console.error('❌ Navigation error:', err);
        this.notificationService.error(
          this.translationService.translate('auth.loginFailed'),
          this.translationService.translate('auth.errors.navigationError')
        );
      });
  }

  /**
   * The code was not entered in time: start again with the password
   */
  onCodeExpired(): void {
    this.twoFactorToken.set(null);
    this.notificationService.error(
      this.translationService.translate('auth.loginFailed'),
      this.translationService.translate('security.login.expired')
    );
  }

  /**
   * Attempt automatic login using refresh token if available
   */
  private async attemptAutoLogin(): Promise<void> {
    const refreshToken = this.tokenService.getRefreshToken();
    const accessToken = this.tokenService.getAccessToken();

    // Check if refresh token exists and is not expired
    if (!refreshToken || this.tokenService.isRefreshTokenExpired()) {
      // No valid refresh token, stay on login page
      return;
    }

    // If we have a valid refresh token but no valid access token, try to refresh
    if (!accessToken || this.tokenService.isExpired()) {
      this.loading.set(true);

      try {
        await firstValueFrom(this.auth.refreshToken({ refreshToken }));
        // Navigate to main page
        this.router
          .navigate(['/private/employees'])
          .then(() => this.loading.set(false))
          .catch(err => {
            console.error('❌ Auto-login navigation error:', err);
            this.loading.set(false);
          });
      } catch (error) {
        console.error('❌ LoginComponent: Auto-login failed', error);
        // Without a connection the session may still be valid, so keep it
        if (error instanceof ConnectionError) {
          this.loading.set(false);
          this.connectionService.showErrorPage();
          return;
        }
        // Clear tokens if refresh fails
        this.tokenService.clearAllTokens();
        this.loading.set(false);
        // Stay on login page, user can manually login
      }
    } else if (accessToken && !this.tokenService.isExpired()) {
      // Already have valid access token, navigate to main page
      this.router.navigate(['/private/employees']).catch(err => {
        console.error('❌ Navigation error:', err);
      });
    }
  }

  /**
   * Translate error message from backend response
   */
  private translateErrorMessage(error: unknown): string {
    let errorMessage = '';

    // Handle HttpErrorResponse
    if (error instanceof HttpErrorResponse) {
      const apiError = error.error;
      if (apiError?.message) {
        errorMessage = apiError.message;
      } else if (apiError?.error) {
        errorMessage = apiError.error;
      }
    }
    // Handle Error object (after interceptor processing)
    else if (error instanceof Error) {
      errorMessage = error.message;
    }
    // Handle generic object
    else if (error && typeof error === 'object' && 'message' in error) {
      errorMessage = String((error as { message: unknown }).message);
    }

    // Fallback to default message
    if (!errorMessage || errorMessage.trim() === '') {
      return this.translationService.translate('auth.errors.default');
    }

    // Map backend error messages to translated messages
    const errorMessageLower = errorMessage.toLowerCase();

    // Invalid credentials
    if (
      errorMessageLower.includes('invalid') &&
      (errorMessageLower.includes('credential') ||
        errorMessageLower.includes('username') ||
        errorMessageLower.includes('password'))
    ) {
      return this.translationService.translate(
        'auth.errors.invalidCredentials'
      );
    }
    // User not found
    if (
      errorMessageLower.includes('user') &&
      errorMessageLower.includes('not found')
    ) {
      return this.translationService.translate('auth.errors.userNotFound');
    }
    // User locked
    if (
      errorMessageLower.includes('locked') ||
      errorMessageLower.includes('blocked')
    ) {
      return this.translationService.translate('auth.errors.userLocked');
    }
    // Network error
    if (
      errorMessageLower.includes('network') ||
      errorMessageLower.includes('connection') ||
      errorMessageLower.includes('timeout') ||
      errorMessageLower.includes('failed to fetch')
    ) {
      return this.translationService.translate('auth.errors.networkError');
    }
    // Server error (5xx)
    if (error instanceof HttpErrorResponse && error.status >= 500) {
      return this.translationService.translate('auth.errors.serverError');
    }

    // Return original message if no translation found
    return errorMessage;
  }

  /**
   * Get error message for a form field
   */
  getFieldError(fieldName: string): string {
    const field = this.loginForm.get(fieldName);
    return field?.hasError('required') && field.touched
      ? this.translationService.translate('form.errors.required')
      : '';
  }
}
