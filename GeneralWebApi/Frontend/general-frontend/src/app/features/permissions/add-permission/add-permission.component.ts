// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/permissions/add-permission/add-permission.component.ts
import { Component, computed, inject, output } from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { Translator, createTranslator } from '../../../Shared/utils/translator';
import { PermissionService } from '@core/services/permission.service';
import { ACTIONS, MODULE_TITLES, getModule } from '../permission-text';

const RESOURCES = [
  'Employees',
  'Departments',
  'Positions',
  'Contracts',
  'Approvals',
  'Users',
  'Roles',
  'Permissions',
  'System',
];

const CATEGORIES = [
  'EmployeeManagement',
  'DepartmentManagement',
  'PositionManagement',
  'ContractManagement',
  'UserManagement',
  'RoleManagement',
  'PermissionManagement',
  'SystemAdministration',
];

@Component({
  selector: 'app-add-permission',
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
export class AddPermissionComponent {
  private permissionService = inject(PermissionService);
  private t = createTranslator();

  permissionCreated = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  readonly formData: FormValues = {
    resource: null,
    action: null,
    category: null,
    description: '',
  };
  formConfig = computed(() => getPermissionForm(this.t));

  save(values: FormValues): void {
    const name = getPermissionName(values);
    this.state.save(
      this.permissionService.createPermission({
        name,
        resource: String(values['resource']),
        action: String(values['action']),
        category: String(values['category']),
        description: String(values['description'] ?? ''),
      }),
      name,
      () => this.permissionCreated.emit()
    );
  }
}

function getPermissionForm(t: Translator): FormConfig {
  const section = 'permission';
  return {
    sections: [
      {
        key: section,
        title: t('permissions.form.permission'),
        description: t('permissions.form.permissionDescription'),
      },
    ],
    fields: [
      {
        key: 'resource',
        type: 'select',
        label: t('permissions.form.resource'),
        required: true,
        options: RESOURCES.map(value => {
          const title = MODULE_TITLES[getModule(value)];
          return {
            value,
            label: title ? t(title) : t('permissions.form.approvals'),
          };
        }),
        section,
      },
      {
        key: 'action',
        type: 'select',
        label: t('permissions.form.action'),
        required: true,
        options: ACTIONS.map(action => ({
          value: action[0].toUpperCase() + action.slice(1),
          label: t(`permissions.actions.${action}`),
        })),
        section,
      },
      {
        key: 'category',
        type: 'select',
        label: t('permissions.form.category'),
        required: true,
        options: CATEGORIES.map(value => ({
          value,
          label: t(
            `permissions.categories.${value[0].toLowerCase()}${value.slice(1)}`
          ),
        })),
        section,
        colSpan: 2,
      },
      {
        key: 'description',
        type: 'textarea',
        label: t('common.description'),
        maxLength: 200,
        section,
        colSpan: 2,
      },
    ],
    summary: {
      title: t('permissions.form.summary'),
      items: [
        {
          key: 'resource',
          label: t('common.name'),
          format: (_, values) => getPermissionName(values),
        },
        { key: 'category' },
      ],
    },
    submitButtonText: t('permissions.tabs.add'),
  };
}

/** For example Employees.Read */
function getPermissionName({ resource, action }: FormValues): string {
  return resource && action ? `${resource}.${action}` : '';
}
