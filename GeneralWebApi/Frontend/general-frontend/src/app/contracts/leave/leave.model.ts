// Path: GeneralWebApi/Frontend/general-frontend/src/app/contracts/leave/leave.model.ts
export const LEAVE_TYPES = ['Annual', 'Sick', 'Unpaid'] as const;
export const LEAVE_STATUSES = [
  'Pending',
  'Approved',
  'Rejected',
  'Withdrawn',
  'Cancelled',
] as const;

export type LeaveType = (typeof LEAVE_TYPES)[number];
export type LeaveStatus = (typeof LEAVE_STATUSES)[number];

export interface LeaveRequest {
  id: number;
  employeeId: number;
  employeeName: string;
  type: LeaveType;
  startDate: string; // Day without time: 2027-03-01
  endDate: string;
  workingDays: number;
  reason: string | null;
  status: LeaveStatus;
  createdAt: string;
  decidedAt: string | null;
  rejectionReason: string | null;
  /** Only in the lists to decide on: annual leave left with this request approved */
  daysLeft: number | null;
}

export interface MyLeave {
  /** False when the account is not linked to an employee */
  hasEmployee: boolean;
  requests: LeaveRequest[];
  /** Annual leave of this year and the next one */
  balances: LeaveBalance[];
}

export interface LeaveBalance {
  year: number;
  entitledDays: number;
  usedDays: number;
  pendingDays: number;
  /** What can still be requested */
  remainingDays: number;
}

export interface CreateLeaveRequest {
  type: string;
  startDate: string;
  endDate: string;
  reason?: string;
}

export interface LeaveSearch {
  searchTerm?: string;
  type?: string;
  status?: string;
  /** Leave with at least one day in the period */
  from?: string;
  to?: string;
  sortBy?: string;
  sortDescending?: boolean;
  pageNumber: number;
  pageSize: number;
}

export interface LeaveSearchRow {
  id: number;
  employeeName: string;
  departmentName: string | null;
  type: LeaveType;
  startDate: string;
  endDate: string;
  workingDays: number;
  status: LeaveStatus;
}
