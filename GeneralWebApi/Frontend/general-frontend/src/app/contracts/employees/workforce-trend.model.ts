export type WorkforceSplit = 'None' | 'Department' | 'EmploymentType' | 'City';

/** One value for every month; see WorkforceTrendDto in the backend */
export interface WorkforceTrendGroup {
  name: string;
  /** Place among the largest groups, which keeps its color. Null for all others together */
  rank: number | null;
  /** At the end of the month. One value more: the first is before the first month */
  headcount: number[];
  hires: number[];
  leavers: number[];
  /** Null if the user may not see them */
  leaveDays: number[] | null;
  salarySum: number[] | null;
  salaryCount: number[] | null;
  endingContracts: number[] | null;
}

export interface WorkforceTrend {
  generatedAt: string;
  firstYear: number;
  firstMonth: number;
  salaryCurrency: string | null;
  groups: WorkforceTrendGroup[];
}

export interface WorkforceTrendFilter {
  split: WorkforceSplit;
  departmentId?: number;
  city?: string;
}
