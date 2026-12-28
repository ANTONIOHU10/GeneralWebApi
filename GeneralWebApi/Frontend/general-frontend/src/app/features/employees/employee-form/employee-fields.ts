// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-form/employee-fields.ts
import {
  FormConfig,
  FormField,
  FormValues,
  SelectOption,
} from '../../../Shared/components/base';
import { FormOptionsService } from '../../../Shared/services';
import { Translator } from '../../../Shared/utils/translator';
import { Employee } from 'app/contracts/employees/employee.model';
import { addMonths, getToday } from '../../contracts/contract-dates';
import {
  EMPLOYMENT_STATUSES,
  EMPLOYMENT_TYPES,
  getEmploymentTypeLabelKey,
  getStatusLabelKey,
} from '../employee-status';

/**
 * Fields to add an employee, or to edit the given one
 */
export function getEmployeeForm(
  t: Translator,
  formOptions: FormOptionsService,
  employee?: Employee | null
): FormConfig {
  const text = (key: string) => t(`employees.form.${key}`);
  const none = text('none');
  const current = (
    value?: number | null,
    label?: string | null
  ): SelectOption[] => [
    { value: null, label: none },
    ...(value ? [{ value, label: label || `#${value}` }] : []),
  ];
  const input = (
    key: string,
    section: string,
    maxLength: number,
    more: Partial<FormField> = {}
  ): FormField => ({
    key,
    type: 'input',
    label: text(key),
    section,
    maxLength,
    ...more,
  });

  return {
    sections: ['personal', 'work', 'address', 'emergency'].map(
      (key, order) => ({
        key,
        title: text(key),
        description: text(`${key}Description`),
        order,
      })
    ),
    fields: [
      input('firstName', 'personal', 50, { required: true }),
      input('lastName', 'personal', 50, { required: true }),
      input('email', 'personal', 100, { required: true, inputType: 'email' }),
      input('phone', 'personal', 20, { inputType: 'tel' }),
      // The API only takes it for a new employee
      input('taxCode', 'personal', 16, {
        required: true,
        hidden: !!employee,
      }),
      {
        key: 'departmentId',
        type: 'select',
        label: t('employees.columns.department'),
        options: current(employee?.departmentId, employee?.department),
        loadOptions: formOptions.departments(none),
        section: 'work',
      },
      {
        key: 'positionId',
        type: 'select',
        label: t('employees.columns.position'),
        options: current(employee?.positionId, employee?.position),
        loadOptions: formOptions.positions(none),
        section: 'work',
      },
      {
        key: 'managerId',
        type: 'select',
        label: t('employees.detail.fields.manager'),
        hidden: !employee,
        options: current(Number(employee?.managerId), employee?.managerName),
        loadOptions: formOptions.managers(none, employee?.id),
        section: 'work',
      },
      {
        key: 'status',
        type: 'select',
        label: t('employees.columns.status'),
        required: true,
        options: EMPLOYMENT_STATUSES.map(value => ({
          value,
          label: t(getStatusLabelKey(value)),
        })),
        section: 'work',
      },
      {
        key: 'hireDate',
        type: 'datepicker',
        label: t('employees.detail.hireDate'),
        required: true,
        validator: value =>
          !employee && value && String(value) > addMonths(getToday(), 12)
            ? text('hireTooFar')
            : null,
        section: 'work',
      },
      {
        key: 'terminationDate',
        type: 'datepicker',
        label: t('employees.detail.terminationDate'),
        hint: text('terminationDateHint'),
        hidden: !employee,
        validator: (value, { hireDate }) =>
          value && hireDate && String(value) <= String(hireDate)
            ? text('endBeforeHire')
            : null,
        section: 'work',
      },
      {
        key: 'employmentType',
        type: 'select',
        label: t('employees.detail.employmentType'),
        required: true,
        options: [
          ...new Set([
            ...EMPLOYMENT_TYPES,
            ...(employee?.employmentType ? [employee.employmentType] : []),
          ]),
        ].map(value => ({ value, label: t(getEmploymentTypeLabelKey(value)) })),
        section: 'work',
      },
      input('employeeNumber', 'work', 20, {
        placeholder: employee ? '' : text('numberHint'),
        readonly: !!employee,
      }),
      {
        key: 'salary',
        type: 'number',
        label: t('employees.detail.salary'),
        min: 0,
        section: 'work',
      },
      input('salaryCurrency', 'work', 3),
      {
        key: 'effectiveDate',
        type: 'datepicker',
        label: text('effectiveDate'),
        hint: text('effectiveDateHint'),
        hidden: !employee,
        validator: (value, { hireDate }) => {
          if (!value) return null;
          if (String(value) > getToday()) return text('dayInFuture');
          // Today is always possible, also before somebody starts
          return String(value) < String(hireDate) && value !== getToday()
            ? text('effectiveBeforeHire')
            : null;
        },
        section: 'work',
      },
      {
        key: 'isManager',
        type: 'checkbox',
        label: text('isManager'),
        hidden: !employee,
        section: 'work',
        colSpan: 2,
      },
      input('street', 'address', 200, { colSpan: 2 }),
      input('city', 'address', 50),
      input('zipCode', 'address', 10),
      input('country', 'address', 50),
      input('contactName', 'emergency', 100),
      input('contactRelation', 'emergency', 50),
      input('contactPhone', 'emergency', 20, { inputType: 'tel' }),
    ],
    submitButtonText: employee
      ? t('common.saveChanges')
      : t('employees.tabs.add'),
  };
}

export function getEmployeeValues(employee?: Employee | null): FormValues {
  return {
    firstName: employee?.firstName ?? '',
    lastName: employee?.lastName ?? '',
    email: employee?.email ?? '',
    phone: employee?.phone ?? '',
    taxCode: '',
    departmentId: employee?.departmentId ?? null,
    positionId: employee?.positionId ?? null,
    managerId: employee?.managerId ? Number(employee.managerId) : null,
    status: employee?.status ?? 'Active',
    hireDate: employee?.hireDate || (employee ? null : getToday()),
    terminationDate: employee?.terminationDate || null,
    employmentType: employee?.employmentType ?? 'FullTime',
    employeeNumber: employee?.employeeNumber ?? '',
    salary: employee?.salary ?? null,
    salaryCurrency: employee ? (employee.salaryCurrency ?? '') : 'EUR',
    effectiveDate: employee ? getToday() : null,
    isManager: employee?.isManager ?? false,
    street: employee?.address?.street ?? '',
    city: employee?.address?.city ?? '',
    zipCode: employee?.address?.zipCode ?? '',
    country: employee?.address?.country ?? '',
    contactName: employee?.emergencyContact?.name ?? '',
    contactRelation: employee?.emergencyContact?.relation ?? '',
    contactPhone: employee?.emergencyContact?.phone ?? '',
  };
}

/** @param employee the one being edited, null for a new one */
export function toEmployee(
  values: FormValues,
  employee?: Employee | null
): Omit<Employee, 'id'> {
  const text = (key: string) => String(values[key] ?? '');
  return {
    firstName: text('firstName'),
    lastName: text('lastName'),
    email: text('email'),
    phone: text('phone'),
    departmentId: values['departmentId'] as number | null,
    positionId: values['positionId'] as number | null,
    status: values['status'] as Employee['status'],
    hireDate: text('hireDate'),
    employmentType: text('employmentType'),
    employeeNumber: text('employeeNumber'),
    salary: (values['salary'] as number | null) ?? undefined,
    salaryCurrency: text('salaryCurrency'),
    address: {
      street: text('street'),
      city: text('city'),
      state: '',
      zipCode: text('zipCode'),
      country: text('country'),
    },
    emergencyContact: {
      name: text('contactName'),
      relation: text('contactRelation'),
      phone: text('contactPhone'),
    },
    ...(employee
      ? {
          managerId: values['managerId'] ? text('managerId') : null,
          terminationDate: (values['terminationDate'] as string) || null,
          effectiveDate: (values['effectiveDate'] as string) || null,
          isManager: !!values['isManager'],
          avatar: employee.avatar,
        }
      : { taxCode: text('taxCode') }),
  };
}
