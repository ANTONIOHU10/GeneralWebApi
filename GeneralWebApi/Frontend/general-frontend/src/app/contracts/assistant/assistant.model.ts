import { LeaveBalance, LeavePreview, LeaveRequest } from '../leave/leave.model';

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
