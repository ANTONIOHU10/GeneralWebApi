// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/users/add-user/add-user.component.ts
import { Component, computed, inject, output } from '@angular/core';
import { BaseFormComponent, FormValues } from '../../../Shared/components/base';
import { FormOptionsService } from '../../../Shared/services/form-options.service';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { UserService } from '@core/services/user.service';
import { getUserForm, getUserValues } from '../user-form';

@Component({
  selector: 'app-add-user',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData"
      [loading]="state.saving()"
      (formSubmit)="save($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class AddUserComponent {
  private userService = inject(UserService);
  private formOptions = inject(FormOptionsService);
  private t = createTranslator();

  userCreated = output<void>();
  cancelled = output<void>();

  private isAdmin = inject(AuthService).getRolesFromToken().includes('Admin');
  readonly state = new SaveState();
  readonly formData = getUserValues();
  formConfig = computed(() =>
    getUserForm(this.t, this.isAdmin, this.formOptions)
  );

  save(values: FormValues): void {
    const text = (key: string) => String(values[key] ?? '');
    this.state.save(
      this.userService.createUser({
        username: text('username'),
        email: text('email'),
        password: text('password'),
        phoneNumber: text('phoneNumber') || undefined,
        role: text('role'),
        firstName: text('firstName') || undefined,
        lastName: text('lastName') || undefined,
      }),
      text('username'),
      () => this.userCreated.emit()
    );
  }
}
