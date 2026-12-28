// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/projects/project-values.ts
import {
  Project,
  ProjectAssignment,
  ProjectDetail,
  SaveProject,
  SaveProjectAssignment,
} from 'app/contracts/projects/project.model';

/** Same limits as the API */
const MAX_BUDGET = 10_000_000_000;
const MAX_YEARS = 10;

export type ProjectStatus = 'planned' | 'running' | 'finished';

/** @param today as YYYY-MM-DD; the first and the last day count */
export function getStatus(
  { startDate, endDate }: Pick<Project, 'startDate' | 'endDate'>,
  today: string
): ProjectStatus {
  if (today < startDate) return 'planned';
  return today > endDate ? 'finished' : 'running';
}

export interface ProjectMonth {
  year: number;
  /** 0 for January */
  month: number;
  salaries: number;
  contributions: number;
  benefits: number;
  cost: number;
  /** All costs up to the end of this month */
  soFar: number;
  isExpected: boolean;
}

export function getMonths(project: ProjectDetail): ProjectMonth[] {
  const [year, month] = project.startDate.split('-').map(Number);
  let soFar = 0;
  return project.salaries.map((salaries, i) => {
    const contributions = project.contributions[i];
    const benefits = project.benefits[i];
    const cost = salaries + contributions + benefits;
    soFar += cost;
    return {
      year: year + Math.floor((month - 1 + i) / 12),
      month: (month - 1 + i) % 12,
      salaries,
      contributions,
      benefits,
      // Only here, so that the errors do not add up
      cost: roundCents(cost),
      soFar: roundCents(soFar),
      isExpected: i >= project.monthsBegun,
    };
  });
}

const roundCents = (value: number): number => Math.round(value * 100) / 100;

/** What is typed: numbers are text until they are saved */
export interface ProjectDraft {
  name: string;
  startDate: string;
  endDate: string;
  budget: string;
}

export const toDraft = (project?: Project | null): ProjectDraft => ({
  name: project?.name ?? '',
  startDate: project?.startDate ?? '',
  endDate: project?.endDate ?? '',
  budget: project ? String(project.budget) : '',
});

type Errors<T> = Partial<Record<keyof T, string>>;

/** The key of an error for each wrong field */
export function checkProject(
  draft: ProjectDraft,
  assignments: ProjectAssignment[] = []
): Errors<ProjectDraft> {
  const { startDate, endDate } = draft;
  const errors: Errors<ProjectDraft> = {};
  const name = draft.name.trim();
  if (!name || name.length > 100) errors.name = 'projects.errors.name';
  const budget = Number(draft.budget);
  if (!(budget >= 0.01 && budget <= MAX_BUDGET)) {
    errors.budget = 'projects.errors.budget';
  }
  if (!startDate) errors.startDate = 'projects.errors.day';
  else if (assignments.some(a => a.startDate < startDate)) {
    errors.startDate = 'projects.errors.assigned';
  }
  if (!endDate) errors.endDate = 'projects.errors.day';
  else if (startDate && endDate < startDate) {
    errors.endDate = 'projects.errors.end';
  } else if (
    startDate &&
    endDate >=
      `${Number(startDate.slice(0, 4)) + MAX_YEARS}${startDate.slice(4)}`
  ) {
    errors.endDate = 'projects.errors.tooLong';
  } else if (assignments.some(a => a.endDate > endDate)) {
    errors.endDate = 'projects.errors.assigned';
  }
  return errors;
}

export const toProject = (draft: ProjectDraft, version = 0): SaveProject => ({
  name: draft.name.trim(),
  startDate: draft.startDate,
  endDate: draft.endDate,
  budget: Number(draft.budget),
  version,
});

export interface AssignmentDraft {
  employeeId: number | null;
  percent: string;
  startDate: string;
  endDate: string;
}

/** A new one lasts as long as the project */
export const toAssignmentDraft = (
  project: Project,
  assignment?: ProjectAssignment
): AssignmentDraft => ({
  employeeId: assignment?.employeeId ?? null,
  percent: assignment ? String(assignment.percent) : '',
  startDate: assignment?.startDate ?? project.startDate,
  endDate: assignment?.endDate ?? project.endDate,
});

export function checkAssignment(
  draft: AssignmentDraft,
  project: Project
): Errors<AssignmentDraft> {
  const errors: Errors<AssignmentDraft> = {};
  const percent = Number(draft.percent);
  if (!draft.employeeId) errors.employeeId = 'projects.errors.employee';
  if (!(Number.isInteger(percent) && percent >= 1 && percent <= 100)) {
    errors.percent = 'projects.errors.percent';
  }
  if (!draft.startDate || draft.startDate < project.startDate) {
    errors.startDate = 'projects.errors.outside';
  }
  if (!draft.endDate || draft.endDate > project.endDate) {
    errors.endDate = 'projects.errors.outside';
  } else if (draft.endDate < draft.startDate) {
    errors.endDate = 'projects.errors.end';
  }
  return errors;
}

export const toAssignment = (
  draft: AssignmentDraft,
  projectId: number,
  version = 0
): SaveProjectAssignment => ({
  projectId,
  employeeId: draft.employeeId!,
  percent: Number(draft.percent),
  startDate: draft.startDate,
  endDate: draft.endDate,
  version,
});
