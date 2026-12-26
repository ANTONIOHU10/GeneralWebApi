// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/permissions/permission-text.ts

// Titles of the modules that have a page
export const MODULE_TITLES: Record<string, string> = {
  employee: 'employees.title',
  department: 'departments.title',
  position: 'positions.title',
  contract: 'contracts.title',
  user: 'users.title',
  role: 'roles.title',
  permission: 'permissions.title',
  system: 'permissions.type.system',
};

export const ACTIONS = [
  'create',
  'read',
  'update',
  'delete',
  'assign',
  'approve',
  'export',
  'admin',
  'config',
  'audit',
  'manage',
];

/** Employees and Employee are the same module */
export function getModule(resource: string): string {
  return resource.toLowerCase().replace(/s$/, '');
}
