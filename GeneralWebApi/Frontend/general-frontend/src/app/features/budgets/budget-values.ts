import {
  Budget,
  DepartmentCost,
  SaveBudget,
} from 'app/contracts/budgets/budget.model';

export const MONTHS = Array.from({ length: 12 }, (_, i) => i);
/** Same limit as the API */
const MAX_AMOUNT = 10_000_000_000;

export const sum = (values: number[]): number =>
  roundCents(values.reduce((total, value) => total + value, 0));

const roundCents = (value: number): number => Math.round(value * 100) / 100;

/** What a department costs in each month */
export const getCosts = (cost: DepartmentCost): number[] =>
  MONTHS.map(i => cost.salaries[i] + cost.contributions[i] + cost.benefits[i]);

export interface BudgetSummary {
  budget: number;
  /** Until the end of the present month */
  soFar: number;
  /** The whole year, if everything goes on like today */
  expected: number;
  /** Less than 0 if the budget is not enough */
  left: number;
}

export function summarize(
  costs: number[],
  budget: number,
  monthsBegun: number
): BudgetSummary {
  const expected = sum(costs);
  return {
    budget,
    soFar: sum(costs.slice(0, monthsBegun)),
    expected,
    left: roundCents(budget - expected),
  };
}

export function combine(departments: DepartmentCost[]): DepartmentCost {
  const add = (key: 'budget' | 'salaries' | 'contributions' | 'benefits') =>
    MONTHS.map(i => sum(departments.map(d => d[key][i])));
  return {
    departmentId: null,
    name: '',
    isDeleted: false,
    budget: add('budget'),
    salaries: add('salaries'),
    contributions: add('contributions'),
    benefits: add('benefits'),
  };
}

/** The same for every month; the last one gets the cents that are left */
export function splitYear(amount: number): number[] {
  const cents = Math.round(amount * 100);
  const month = Math.floor(cents / 12);
  return MONTHS.map(i => (i < 11 ? month : cents - month * 11) / 100);
}

/** What is typed: numbers are text until they are saved */
export interface DepartmentDraft {
  year: string;
  months: string[];
}

export interface BudgetDraft {
  total: string;
  departments: Record<number, DepartmentDraft>;
}

/** null if it is not an amount. Nothing typed is 0 */
export function toAmount(text: string): number | null {
  const value = Number(text);
  return value >= 0 && value <= MAX_AMOUNT ? roundCents(value) : null;
}

const toText = (value: number): string => (value ? String(value) : '');

const toDepartmentDraft = (months: number[]): DepartmentDraft => ({
  year: toText(sum(months)),
  months: months.map(toText),
});

export const toDraft = (budget: Budget): BudgetDraft => ({
  total: toText(budget.total ?? 0),
  departments: Object.fromEntries(
    budget.departments
      .filter(d => d.departmentId !== null)
      .map(d => [d.departmentId, toDepartmentDraft(d.budget)])
  ),
});

export function typeYear(year: string): DepartmentDraft {
  const amount = toAmount(year);
  return { year, months: splitYear(amount ?? 0).map(toText) };
}

export function typeMonth(
  draft: DepartmentDraft,
  month: number,
  text: string
): DepartmentDraft {
  const months = draft.months.map((old, i) => (i === month ? text : old));
  return { year: toText(sum(months.map(m => toAmount(m) ?? 0))), months };
}

/** As much as each department is expected to cost, rounded up to hundreds */
export function propose(budget: Budget, draft: BudgetDraft): BudgetDraft {
  const departments = { ...draft.departments };
  for (const cost of budget.departments) {
    if (cost.departmentId === null || cost.isDeleted) continue;
    departments[cost.departmentId] = toDepartmentDraft(
      // The cents before: 300.00000000000006 is not more than 300
      getCosts(cost).map(value => Math.ceil(roundCents(value) / 100) * 100)
    );
  }
  const all = Object.values(departments).map(d => toAmount(d.year) ?? 0);
  return { total: draft.total || toText(sum(all)), departments };
}

export interface DraftCheck {
  allocated: number;
  /** null while the total is not an amount */
  unallocated: number | null;
  /** The departments with something that is not an amount */
  wrong: ReadonlySet<number>;
  valid: boolean;
}

export function checkDraft(draft: BudgetDraft): DraftCheck {
  const wrong = new Set<number>();
  let allocated = 0;
  for (const [id, { year, months }] of Object.entries(draft.departments)) {
    const amounts = months.map(toAmount);
    if (toAmount(year) === null || amounts.includes(null)) {
      wrong.add(Number(id));
    }
    allocated += sum(amounts.map(amount => amount ?? 0));
  }
  allocated = roundCents(allocated);
  const total = toAmount(draft.total);
  const unallocated = total === null ? null : roundCents(total - allocated);
  return {
    allocated,
    unallocated,
    wrong,
    valid: !!total && !wrong.size && unallocated !== null && unallocated >= 0,
  };
}

/** Only for a draft without mistakes */
export const toSave = (draft: BudgetDraft, version: number): SaveBudget => ({
  total: toAmount(draft.total) ?? 0,
  version,
  departments: Object.entries(draft.departments)
    .map(([id, { months }]) => ({
      departmentId: Number(id),
      months: months.map(month => toAmount(month) ?? 0),
    }))
    .filter(({ months }) => months.some(month => month > 0)),
});
