// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/change-password-modal/change-password-modal.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import { throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import {
  BaseFormComponent,
  BaseModalComponent,
  FormConfig,
  FormField,
  FormValues,
} from '../base';
import { SaveState } from '../../utils/save-state';
import { createTranslator } from '../../utils/translator';
import { AuthService } from '@core/services/auth.service';
import { TokenService } from '@core/services/token.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';

// Same rules as the API
const PASSWORD_RULES = [
  { key: 'minLength', pattern: /^.{8,}$/ },
  { key: 'uppercase', pattern: /[A-Z]/ },
  { key: 'lowercase', pattern: /[a-z]/ },
  { key: 'number', pattern: /[0-9]/ },
  { key: 'special', pattern: /[@$!%*?&]/ },
];
const MIN_DIFFERENCES = 4;

@Component({
  selector: 'app-change-password-modal',
  standalone: true,
  imports: [BaseModalComponent, BaseFormComponent, TranslatePipe],
  templateUrl: './change-password-modal.component.html',
})
export class ChangePasswordModalComponent {
  private authService = inject(AuthService);
  private tokenService = inject(TokenService);
  private t = createTranslator();

  isOpen = input(false);
  username = input('');
  closeEvent = output<void>();
  passwordChanged = output<void>();

  readonly state = new SaveState();
  readonly formData: FormValues = {
    oldPassword: '',
    newPassword: '',
    confirmPassword: '',
  };

  formConfig = computed<FormConfig>(() => {
    const text = (key: string) => this.t(`auth.changePassword.${key}`);
    const password = (
      key: string,
      validator?: FormField['validator']
    ): FormField => ({
      key,
      type: 'input',
      inputType: 'password',
      label: text(`fields.${key}`),
      required: true,
      validator,
    });
    return {
      layout: { columns: 1 },
      fields: [
        password('oldPassword'),
        {
          ...password('newPassword', (value, { oldPassword }) => {
            const newPassword = String(value ?? '');
            if (!newPassword) return null;
            const broken = PASSWORD_RULES.find(
              ({ pattern }) => !pattern.test(newPassword)
            );
            if (broken) return text(`validation.${broken.key}`);
            return oldPassword &&
              countDifferences(String(oldPassword), newPassword) <
                MIN_DIFFERENCES
              ? text('errors.insufficientDifferenceMessage')
              : null;
          }),
          hint: text('fields.newPasswordHint'),
        },
        password('confirmPassword', (value, { newPassword }) =>
          value && value !== newPassword
            ? text('errors.passwordMismatchMessage')
            : null
        ),
      ],
      submitButtonText: text('buttons.submit'),
    };
  });

  save(values: FormValues): void {
    this.state.save(
      this.authService
        .updatePassword({
          username: this.username(),
          oldPassword: String(values['oldPassword']),
          newPassword: String(values['newPassword']),
          refreshToken: this.tokenService.getRefreshToken() ?? undefined,
        })
        .pipe(
          catchError(error =>
            throwError(() =>
              /(current|old) password.*incorrect/i.test(error.message)
                ? new Error(
                    this.t('auth.changePassword.errors.oldPasswordIncorrect')
                  )
                : error
            )
          )
        ),
      this.t('auth.changePassword.success.message'),
      () => {
        this.passwordChanged.emit();
        this.closeEvent.emit();
      }
    );
  }
}

/** Characters that differ at the same place, and those only one of them has */
function countDifferences(a: string, b: string): number {
  const shorter = Math.min(a.length, b.length);
  let count = Math.abs(a.length - b.length);
  for (let i = 0; i < shorter; i++) {
    if (a[i] !== b[i]) count++;
  }
  return count;
}
