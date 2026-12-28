// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/audit-logs/audit-log-text.ts
import { BadgeVariant } from '../../Shared/components/base';
import { Translator } from '../../Shared/utils/translator';
import { BackendAuditLog } from '@core/services/audit-log.service';
import { toActivity } from '../dashboard/activity';

export const SEVERITIES = ['Info', 'Warning', 'Error', 'Critical'];

/** What the API records, as named in its paths */
export const MODULES = [
  'Employees',
  'Contracts',
  'ContractTemplates',
  'Departments',
  'Positions',
  'Tasks',
  'Users',
  'Roles',
  'Permissions',
  'Document',
  'Notifications',
  'Auth',
  'CompanySettings',
];

// Requests around the sign-in, told apart by the end of the path
const AUTH_EVENTS = [
  'refresh',
  'register',
  'forgot-password',
  'verify-reset-token',
  'reset-password',
  'update-password',
];

/** What happened, in words */
export function getEventText(t: Translator, log: BackendAuditLog): string {
  const activity = toActivity(log);
  if (activity) {
    return t(activity.textKey, {
      entity: activity.entityKey ? t(activity.entityKey) : '',
    });
  }
  const step = log.requestPath.split('/').pop() ?? '';
  if (log.entityType === 'Auth' && AUTH_EVENTS.includes(step)) {
    return t(`auditLogs.events.${step}`);
  }
  const action = log.action.toLowerCase();
  const module = getModuleText(t, log.category || log.entityType);
  return ['create', 'update', 'delete'].includes(action)
    ? t(`auditLogs.events.${action}`, { module })
    : `${module}: ${log.action}`;
}

/** The item it was done to, and why it failed */
export function getEventDetails(t: Translator, log: BackendAuditLog): string {
  return [
    /^\d+$/.test(log.entityId) ? `#${log.entityId}` : '',
    log.isSuccess
      ? ''
      : t('auditLogs.failed', { error: log.errorMessage || log.severity }),
  ]
    .filter(Boolean)
    .join(' · ');
}

/** Unknown modules are shown as they are */
export function getModuleText(t: Translator, module: string): string {
  return MODULES.includes(module) ? t(`auditLogs.modules.${module}`) : module;
}

export function getSeverityText(t: Translator, severity: string): string {
  return SEVERITIES.includes(severity)
    ? t(`auditLogs.severities.${severity}`)
    : severity;
}

export function getSeverityVariant(severity: string): BadgeVariant {
  switch (severity) {
    case 'Critical':
    case 'Error':
      return 'danger';
    case 'Warning':
      return 'warning';
    default:
      return 'secondary';
  }
}

/** The API adds "(localhost)" to the address */
export function getIpAddress({ ipAddress }: BackendAuditLog): string {
  return ipAddress?.replace(' (localhost)', '') || '–';
}
