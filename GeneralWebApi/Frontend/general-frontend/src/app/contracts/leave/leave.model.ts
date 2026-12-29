// Path: GeneralWebApi/Frontend/general-frontend/src/app/contracts/leave/leave.model.ts
export const LEAVE_TYPES = ['Annual', 'Sick', 'Unpaid'] as const;
export const LEAVE_STATUSES = [
  'Pending',
  'Approved',
  'Rejected',
  'Withdrawn',
  'Cancelled',
] as const;

export const DAY_PARTS = ['Morning', 'Afternoon'] as const;

export type DayPart = (typeof DAY_PARTS)[number];
export type LeaveType = (typeof LEAVE_TYPES)[number];
export type LeaveStatus = (typeof LEAVE_STATUSES)[number];

export interface LeaveRequest {
  id: number;
  employeeId: number;
  employeeName: string;
  type: LeaveType;
  startDate: string; // Day without time: 2027-03-01
  endDate: string;
  /** Half of the only day, null for whole days */
  dayPart: DayPart | null;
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
  /** From last year to the next one */
  holidays: Holiday[];
}

/** Day that is not counted as leave */
export interface Holiday {
  date: string;
  /** Of a national holiday; one of the company has a name */
  key: string | null;
  name: string | null;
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
  dayPart?: string;
  reason?: string;
}

/** What the assistant has prepared */
export interface LeavePreview {
  /** Confirms it, once and for a short time */
  id: string;
  type: LeaveType;
  startDate: string;
  endDate: string;
  dayPart: DayPart | null;
  workingDays: number;
  reason: string | null;
  /** Annual leave after this request, null for other types */
  daysLeft: number | null;
}

/** One page of a list of leave */
export interface LeaveListQuery {
  /** Part of the name of the employee */
  searchTerm?: string;
  sortBy?: string;
  sortDescending?: boolean;
  pageNumber: number;
  pageSize: number;
}

export interface LeaveSearch extends LeaveListQuery {
  type?: string;
  status?: string;
  /** Leave with at least one day in the period */
  from?: string;
  to?: string;
}

export interface LeaveSearchRow {
  id: number;
  employeeName: string;
  departmentName: string | null;
  type: LeaveType;
  startDate: string;
  endDate: string;
  /** Half of the only day, null for whole days */
  dayPart: DayPart | null;
  workingDays: number;
  status: LeaveStatus;
}
