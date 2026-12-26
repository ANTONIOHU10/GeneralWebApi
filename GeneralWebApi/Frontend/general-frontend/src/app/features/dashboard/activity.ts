import { BackendAuditLog } from '@core/services/audit-log.service';

// What people work with. Sign-ins, notifications and requests are left out.
const ENTITY_ICONS: Record<string, string> = {
  Contracts: 'description',
  ContractTemplates: 'content_copy',
  Employees: 'group',
  Departments: 'business',
  Positions: 'work_outline',
  Tasks: 'task_alt',
  Users: 'person_outline',
  Roles: 'key',
  Permissions: 'security',
  Document: 'attach_file',
};

// Steps of a contract are recorded as a creation or an update, only the path tells them apart
const CONTRACT_STEPS = [
  { path: /\/submit-approval$/i, key: 'submitted', icon: 'send' },
  { path: /\/approve$/i, key: 'approved', icon: 'check_circle_outline' },
  { path: /\/reject$/i, key: 'rejected', icon: 'close' },
  { path: /\/renew$/i, key: 'renewed', icon: 'autorenew' },
];

export interface Activity {
  id: number;
  icon: string;
  textKey: string;
  entityKey: string | null; // Text of the {{entity}} in the main text
  details: string;
  createdAt: string;
}

/**
 * Entry of the activity list for an audit log, null if it is not shown
 */
export function toActivity(log: BackendAuditLog): Activity | null {
  const icon = ENTITY_ICONS[log.entityType];
  const action = log.action.toLowerCase();
  if (!icon || !['create', 'update', 'delete'].includes(action)) return null;

  const step =
    log.entityType === 'Contracts'
      ? CONTRACT_STEPS.find(({ path }) => path.test(log.requestPath))
      : undefined;
  const id = /^\d+$/.test(log.entityId) ? `#${log.entityId}` : '';
  return {
    id: log.id,
    icon: step?.icon ?? icon,
    textKey: `dashboard.activity.${step?.key ?? action}`,
    entityKey: step ? null : `dashboard.entities.${log.entityType}`,
    details: [log.userName, id].filter(Boolean).join(' · '),
    createdAt: log.createdAt,
  };
}
