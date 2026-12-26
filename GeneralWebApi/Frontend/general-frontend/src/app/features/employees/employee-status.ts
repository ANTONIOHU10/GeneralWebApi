// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-status.ts
import { BadgeVariant } from '../../Shared/components/base';

/**
 * Badge variant of an employment status, the same in every employee view
 */
export function getStatusVariant(status?: string): BadgeVariant {
  switch (status?.toLowerCase()) {
    case 'active':
      return 'success';
    case 'inactive':
      return 'secondary';
    case 'onleave':
      return 'warning';
    case 'terminated':
      return 'danger';
    default:
      return 'primary';
  }
}

/**
 * Translation key of an employment status
 */
export function getStatusLabelKey(status?: string): string {
  const value = status || 'Active';
  const key = value.charAt(0).toLowerCase() + value.slice(1);
  return `employees.detail.options.employmentStatus.${key}`;
}

export const EMPLOYMENT_STATUSES = [
  'Active',
  'Inactive',
  'OnLeave',
  'Terminated',
];

export const EMPLOYMENT_TYPES = ['FullTime', 'PartTime', 'Contract', 'Intern'];

/**
 * Translation key of an employment type. Unknown values are shown as they are.
 */
export function getEmploymentTypeLabelKey(type = ''): string {
  return EMPLOYMENT_TYPES.includes(type)
    ? `employees.detail.options.employmentType.${type.charAt(0).toLowerCase()}${type.slice(1)}`
    : type;
}
