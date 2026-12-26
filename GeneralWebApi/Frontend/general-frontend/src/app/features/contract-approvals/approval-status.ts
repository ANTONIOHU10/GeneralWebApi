// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/approval-status.ts
import { BadgeVariant } from '../../Shared/components/base';

export const APPROVAL_STATUSES = [
  'Pending',
  'Approved',
  'Rejected',
  'Cancelled',
] as const;

/**
 * Badge variant of an approval status
 */
export function getApprovalStatusVariant(status?: string): BadgeVariant {
  switch (status) {
    case 'Pending':
      return 'warning';
    case 'Approved':
      return 'success';
    case 'Rejected':
      return 'danger';
    default:
      return 'secondary';
  }
}

/**
 * Translation key of an approval status
 */
export function getApprovalStatusLabelKey(status = 'Pending'): string {
  return `contractApprovals.filterOptions.${status.toLowerCase()}`;
}
