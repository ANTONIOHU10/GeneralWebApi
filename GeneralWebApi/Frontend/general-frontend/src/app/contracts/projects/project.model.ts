/** A project and what its employees cost, with the estimated contributions */
export interface Project {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
  /** For the whole time */
  budget: number;
  currency: string;
  employeeCount: number;
  /** Until the end of the present month */
  costSoFar: number;
  /** Until the end of the project */
  expectedCost: number;
  version: number;
}

export interface ProjectDetail extends Project {
  /** How many months of the project have begun: the costs of the others are expected */
  monthsBegun: number;
  contributionPercent: number;
  /** One value for every month of the project */
  salaries: number[];
  contributions: number[];
  benefits: number[];
  assignments: ProjectAssignment[];
}

/** The part of the working time that an employee gives to the project */
export interface ProjectAssignment {
  id: number;
  employeeId: number;
  employeeName: string;
  departmentName: string | null;
  percent: number;
  startDate: string;
  endDate: string;
  expectedCost: number;
  version: number;
}

export interface SaveProject {
  name: string;
  startDate: string;
  endDate: string;
  budget: number;
  version: number;
}

export interface SaveProjectAssignment {
  projectId: number;
  employeeId: number;
  percent: number;
  startDate: string;
  endDate: string;
  version: number;
}
