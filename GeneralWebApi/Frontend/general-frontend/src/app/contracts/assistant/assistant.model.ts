import { Checklist } from '@core/services/checklist.service';
import { EmployeeBenefit } from '../benefits/benefit.model';
import { WorkforceTrend } from '../employees/workforce-trend.model';
import {
  LeaveBalance,
  LeavePreview,
  LeaveRequest,
  LeaveSearchRow,
} from '../leave/leave.model';
import { Project } from '../projects/project.model';
import { TaskListDto } from '../tasks/task.model';

/** Same values as SearchStrategy in the API */
export const SEARCHES = ['Vectors', 'Keywords', 'Hybrid'] as const;
export type Search = (typeof SEARCHES)[number];

export interface AssistantQuestion {
  question: string;
  /** Only for admins: another search than the configured one */
  search?: Search;
  /** Only for admins: how many passages */
  passages?: number;
  /** Only for admins: no answer, because a model can cost money */
  onlySearch?: boolean;
}

export interface AssistantPassage {
  document: string;
  title: string;
  heading: string;
  text: string;
}

export interface AssistantRun {
  search: Search;
  /** Everything that was found, best first */
  passages: AssistantPassage[];
}

/** Data of the person who asks. Which of the lists is there depends on the tool. */
export interface AssistantToolResult {
  tool: string;
  /** False when the account is not linked to an employee */
  hasEmployee: boolean;
  balances: LeaveBalance[] | null;
  /** The latest ones */
  requests: LeaveRequest[] | null;
  totalRequests: number;
  /** The filters that the model chose, null for all */
  status: string | null;
  type: string | null;
  year: number | null;
  /** Leave that is requested only when the person confirms it */
  proposal: LeavePreview | null;
  /** Why it cannot be requested. Without this and a proposal, the days are missing. */
  problem: string | null;
  /** The days that the lists are limited to. Only `to` for leave without a first day */
  from?: string | null;
  to?: string | null;
  /** The department that was found, or the text for which none was found */
  department?: string | null;
  /** To choose from, when it is not clear which one was meant */
  departmentNames?: string[] | null;
  /** The figures of `year` are calculated from its months. One group without `groupBy` */
  statistics?: WorkforceTrend | null;
  groupBy?: 'Department' | 'EmploymentType' | 'City' | null;
  /** This person may not see what the question asks for */
  isPrivate?: boolean;
  people?: DirectoryPerson[] | null;
  missingData?: MissingData | null;
  budget?: AssistantBudget | null;
  projects?: Project[] | null;
  benefits?: EmployeeBenefit[] | null;
  tasks?: TaskListDto[] | null;
  teamLeave?: LeaveSearchRow[] | null;
  checklists?: Checklist[] | null;
  /** How many there are of these, also those that are not in the list */
  total?: number;
  /** A task that is created only when the person confirms it */
  task?: TaskProposal | null;
  /** The names of the tools of this person, when the answer is what the assistant can do */
  abilities: string[] | null;
}

/** What everybody may know about a colleague */
export interface DirectoryPerson {
  id: number;
  name: string;
  department: string | null;
  position: string | null;
  manager: string | null;
  email: string;
  /** Only for who has not started yet */
  startsOn: string | null;
}

/** Same values as EmployeeInformation in the API */
export type EmployeeInformation =
  | 'Phone'
  | 'Address'
  | 'EmergencyContact'
  | 'TaxCode'
  | 'Department'
  | 'Position';

/** Says what is missing, never what is there */
export interface MissingData {
  counts: { name: EmployeeInformation; count: number }[];
  rows: {
    id: number;
    name: string;
    department: string | null;
    missing: EmployeeInformation[];
  }[];
}

export interface AssistantBudget {
  /** False without a budget for the year: then there are only costs */
  exists: boolean;
  currency: string | null;
  contributionPercent: number;
  /** The company and its departments, or only the named department */
  rows: {
    kind: 'Company' | 'Department' | 'NoDepartment';
    name: string;
    budget: number;
    costSoFar: number;
    expectedCost: number;
  }[];
}

export interface TaskProposal {
  id: string;
  title: string;
  dueDate: string | null;
}

export interface AssistantAnswer {
  /** null when the documents do not have the answer */
  answer: string | null;
  /** Not written by a model */
  simulated: boolean;
  sources: AssistantPassage[];
  toolResults: AssistantToolResult[];
  /** Only for admins */
  run: AssistantRun | null;
}
