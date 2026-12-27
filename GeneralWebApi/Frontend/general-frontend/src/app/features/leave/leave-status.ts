// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-status.ts
import { BadgeVariant } from '../../Shared/components/base';
import { LeaveStatus } from 'app/contracts/leave/leave.model';

export const STATUS_VARIANTS: Record<LeaveStatus, BadgeVariant> = {
  Pending: 'warning',
  Approved: 'success',
  Rejected: 'danger',
  Withdrawn: 'secondary',
  Cancelled: 'secondary',
};
