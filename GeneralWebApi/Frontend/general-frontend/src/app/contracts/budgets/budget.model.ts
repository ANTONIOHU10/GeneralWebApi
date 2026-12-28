/** The budget of a year and what the employees cost in it */
export interface Budget {
  year: number;
  /** null if there is no budget for this year yet */
  total: number | null;
  currency: string | null;
  /** Sent back with a change; 0 without a budget */
  version: number;
  /** How many months have begun: the costs of the others are expected */
  monthsBegun: number;
  contributionPercent: number;
  departments: DepartmentCost[];
}

/** One value for every month */
export interface DepartmentCost {
  /** null for the employees without a department */
  departmentId: number | null;
  name: string;
  /** It keeps its past, but gets no new budget */
  isDeleted: boolean;
  budget: number[];
  salaries: number[];
  contributions: number[];
  benefits: number[];
}

export interface SaveBudget {
  total: number;
  version: number;
  departments: { departmentId: number; months: number[] }[];
}
