import { Notification } from 'app/contracts/notifications/notification.model';

export interface NotificationLook {
  icon: string;
  tone: 'bad' | 'good' | 'neutral';
}

const TYPE_ICONS: Record<string, string> = {
  approval: 'pending_actions',
  leave: 'event_available',
  task: 'schedule',
  contract: 'description',
  system: 'settings',
  audit: 'security',
  employee: 'person',
};

/**
 * Icon and color of a notification
 */
export function getNotificationLook(
  notification: Notification
): NotificationLook {
  switch (getApprovalResult(notification)) {
    case 'rejected':
      return { icon: 'close', tone: 'bad' };
    case 'approved':
      return { icon: 'check', tone: 'good' };
    default:
      return {
        icon: TYPE_ICONS[notification.type] ?? 'notifications',
        tone: 'neutral',
      };
  }
}

/**
 * Result reported by an approval, leave or contact change notification, null if it is still open.
 * The list has no field for it: "required" and "approved" have the same icon.
 */
export function getApprovalResult({
  type,
  icon,
  title,
}: Notification): 'approved' | 'rejected' | null {
  if (!['approval', 'leave', 'employee'].includes(type)) return null;
  if (icon === 'cancel') return 'rejected';
  return icon === 'check_circle' && !/required/i.test(title)
    ? 'approved'
    : null;
}
