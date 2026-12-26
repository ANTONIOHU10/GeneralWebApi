// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/approval-status.ts
import { BadgeVariant } from '../../Shared/components/base';
import { ContractApproval } from 'app/contracts/contract-approvals/contract-approval.model';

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
 * Number of steps that are already approved
 */
export function getFinishedSteps({ approvalSteps }: ContractApproval): number {
  return approvalSteps.filter(step => step.status === 'Approved').length;
}

/**
 * Translation key of an approval status
 */
export function getApprovalStatusLabelKey(status = 'Pending'): string {
  return `contractApprovals.filterOptions.${status.toLowerCase()}`;
}
