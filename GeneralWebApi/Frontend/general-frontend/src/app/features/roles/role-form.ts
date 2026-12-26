// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/roles/role-form.ts
import { map } from 'rxjs/operators';
import {
  FormConfig,
  FormValues,
  SelectOption,
} from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import { PermissionService } from '@core/services/permission.service';
import {
  CreateRoleRequest,
  Permission,
  Role,
} from '@core/services/role.service';

/**
 * Form to add a role, or to edit the given one
 */
export function getRoleForm(
  t: Translator,
  permissionService: PermissionService,
  role?: Role | null
): FormConfig {
  return {
    sections: [
      { key: 'role', title: t('roles.form.role'), order: 0 },
      {
        key: 'permissions',
        title: t('roles.form.permissions'),
        description: t('roles.form.permissionsDescription'),
        order: 1,
      },
    ],
    layout: { columns: 1 },
    fields: [
      {
        key: 'name',
        type: 'input',
        label: t('roles.form.name'),
        required: true,
        maxLength: 50,
        validator: value => {
          const name = String(value ?? '').trim();
          return !name || /^[a-zA-Z0-9\s_-]{2,}$/.test(name)
            ? null
            : t('roles.form.nameInvalid');
        },
        section: 'role',
      },
      {
        key: 'description',
        type: 'textarea',
        label: t('common.description'),
        maxLength: 200,
        section: 'role',
      },
      {
        key: 'permissionIds',
        type: 'select',
        label: t('roles.form.permissions'),
        multiple: true,
        options: (role?.permissions ?? []).map(toOption),
        loadOptions: searchTerm =>
          permissionService
            .getPermissions()
            .pipe(
              map(permissions =>
                permissions
                  .filter(({ name, description }) =>
                    `${name} ${description}`
                      .toLowerCase()
                      .includes(searchTerm.toLowerCase())
                  )
                  .map(toOption)
              )
            ),
        section: 'permissions',
      },
    ],
    submitButtonText: t('roles.tabs.add'),
  };
}

export function getRoleValues(role?: Role | null): FormValues {
  return {
    name: role?.name ?? '',
    description: role?.description ?? '',
    permissionIds: (role?.permissions ?? []).map(({ id }) => id),
  };
}

export function toRoleRequest(values: FormValues): CreateRoleRequest {
  return {
    name: String(values['name']),
    description: String(values['description'] ?? ''),
    permissionIds: (values['permissionIds'] as number[] | null) ?? [],
  };
}

function toOption({ id, name, description }: Permission): SelectOption {
  return { value: id, label: name, description: description ?? undefined };
}
