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

export interface AssistantAnswer {
  /** null when the documents do not have the answer */
  answer: string | null;
  /** Not written by a model */
  simulated: boolean;
  sources: AssistantPassage[];
  /** Only for admins */
  run: AssistantRun | null;
}
