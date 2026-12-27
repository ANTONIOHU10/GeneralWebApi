// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/users/user-form.ts
import { FormConfig, FormValues } from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import { FormOptionsService } from '../../Shared/services/form-options.service';
import { UserWithEmployee } from '@core/services/user.service';

export const USER_ROLES = ['Admin', 'Manager', 'User'];

/**
 * Form to add a user, or to edit the given one
 * @param isAdmin only an admin may give another role than User, or choose the
 *   employee of an existing user
 */
export function getUserForm(
  t: Translator,
  isAdmin: boolean,
  formOptions: FormOptionsService,
  user?: UserWithEmployee | null
): FormConfig {
  const field = (key: string) => t(`users.form.${key}`);
  // Names are those of the employee: filled in without one, they create it
  const hasNames = !user || !!user.employeeId;
  // They belong to the current employee, not to one just chosen
  const sameEmployee = ({ employeeId }: FormValues) =>
    !user || !isAdmin || employeeId === user.employeeId;

  return {
    sections: [
      { key: 'account', title: field('account'), order: 0 },
      {
        key: 'employee',
        title: field('employee'),
        description: user ? '' : field('employeeDescription'),
        order: 1,
      },
      { key: 'password', title: field('password'), order: 2 },
    ],
    fields: [
      {
        key: 'username',
        type: 'input',
        label: field('username'),
        required: true,
        maxLength: 100,
        section: 'account',
      },
      {
        key: 'email',
        type: 'input',
        inputType: 'email',
        label: field('email'),
        required: true,
        maxLength: 100,
        section: 'account',
      },
      {
        key: 'phoneNumber',
        type: 'input',
        inputType: 'tel',
        label: field('phone'),
        maxLength: 20,
        section: 'account',
      },
      {
        key: 'role',
        type: 'select',
        label: field('role'),
        required: true,
        disabled: !isAdmin,
        hint: isAdmin ? '' : field('roleHint'),
        options: USER_ROLES.map(role => ({
          value: role,
          label: getRoleLabel(t, role),
        })),
        section: 'account',
      },
      {
        key: 'employeeId',
        type: 'select',
        label: field('linkedEmployee'),
        hint: field('linkedEmployeeHint'),
        hidden: !user || !isAdmin,
        options: user?.employeeId
          ? [
              {
                value: user.employeeId,
                label: user.employeeName || `#${user.employeeId}`,
              },
            ]
          : [],
        loadOptions: formOptions.employees(field('noEmployee')),
        section: 'employee',
      },
      {
        key: 'firstName',
        type: 'input',
        label: field('firstName'),
        required: !!user?.employeeId,
        maxLength: 50,
        hidden: !hasNames,
        visibleWhen: sameEmployee,
        section: 'employee',
      },
      {
        key: 'lastName',
        type: 'input',
        label: field('lastName'),
        required: !!user?.employeeId,
        maxLength: 50,
        hidden: !hasNames,
        visibleWhen: sameEmployee,
        section: 'employee',
      },
      {
        key: 'password',
        type: 'input',
        inputType: 'password',
        label: field('password'),
        required: !user,
        maxLength: 100,
        hidden: !!user,
        validator: value =>
          value && String(value).length < 6
            ? t('form.errors.minLength', { count: 6 })
            : null,
        section: 'password',
      },
      {
        key: 'confirmPassword',
        type: 'input',
        inputType: 'password',
        label: field('confirmPassword'),
        required: !user,
        hidden: !!user,
        validator: (value, { password }) =>
          value && value !== password ? field('passwordsDiffer') : null,
        section: 'password',
      },
    ],
    submitButtonText: t('users.tabs.add'),
  };
}

export function getUserValues(user?: UserWithEmployee | null): FormValues {
  const [firstName = '', ...lastNames] = (user?.employeeName ?? '')
    .trim()
    .split(' ');
  return {
    username: user?.username ?? '',
    email: user?.email ?? '',
    phoneNumber: user?.phoneNumber ?? '',
    role: user?.role ?? 'User',
    employeeId: user?.employeeId ?? null,
    firstName,
    lastName: lastNames.join(' '),
    password: '',
    confirmPassword: '',
  };
}

export function getRoleLabel(t: Translator, role: string): string {
  return USER_ROLES.includes(role)
    ? t(`employees.detail.options.role.${role.toLowerCase()}`)
    : role;
}
