// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/roles/add-role/add-role.component.ts
import { Component, computed, inject, output } from '@angular/core';
import { BaseFormComponent, FormValues } from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { PermissionService } from '@core/services/permission.service';
import { RoleService } from '@core/services/role.service';
import { getRoleForm, getRoleValues, toRoleRequest } from '../role-form';

@Component({
  selector: 'app-add-role',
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
export class AddRoleComponent {
  private roleService = inject(RoleService);
  private permissionService = inject(PermissionService);
  private t = createTranslator();

  roleCreated = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  readonly formData = getRoleValues();
  formConfig = computed(() => getRoleForm(this.t, this.permissionService));

  save(values: FormValues): void {
    const role = toRoleRequest(values);
    this.state.save(this.roleService.createRole(role), role.name, () =>
      this.roleCreated.emit()
    );
  }
}
