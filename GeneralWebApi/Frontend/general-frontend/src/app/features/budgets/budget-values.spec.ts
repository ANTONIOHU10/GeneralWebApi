import { Budget, DepartmentCost } from 'app/contracts/budgets/budget.model';
import {
  checkDraft,
  combine,
  getCosts,
  propose,
  splitYear,
  sum,
  summarize,
  toDraft,
  toSave,
  typeMonth,
  typeYear,
} from './budget-values';

const every = (amount: number) => Array<number>(12).fill(amount);

const cost = (
  departmentId: number | null,
  values: Partial<DepartmentCost> = {}
): DepartmentCost => ({
  departmentId,
  name: `Department ${departmentId}`,
  isDeleted: false,
  budget: every(0),
  salaries: every(0),
  contributions: every(0),
  benefits: every(0),
  ...values,
});

const budget = (...departments: DepartmentCost[]): Budget => ({
  year: 2027,
  total: 50_000,
  currency: 'EUR',
  version: 3,
  monthsBegun: 3,
  contributionPercent: 30,
  departments,
});

describe('budget values', () => {
  it('adds up what a department costs', () => {
    const department = cost(1, {
      salaries: every(1000),
      contributions: every(300),
      benefits: [500, ...every(0).slice(1)],
    });
    const costs = getCosts(combine([department, cost(null)]));
    expect(costs.slice(0, 2)).toEqual([1800, 1300]);
    expect(summarize(costs, 16_000, 3)).toEqual({
      budget: 16_000,
      soFar: 4400,
      expected: 16_100,
      left: -100,
    });
    expect(summarize(costs, 16_000, 0).soFar).toBe(0);
  });

  it.each([1200, 1000, 0.05, 99_999.99])(
    'divides %d over the months without losing a cent',
    amount => {
      const months = splitYear(amount);
      expect(months).toHaveLength(12);
      expect(sum(months)).toBe(amount);
    }
  );

  it('keeps the year and its months together', () => {
    const typed = typeYear('1200');
    expect(typed.months[4]).toBe('100');
    const changed = typeMonth(typed, 0, '250.5');
    expect(changed.year).toBe('1350.5');
    expect(changed.months.slice(0, 2)).toEqual(['250.5', '100']);
  });

  it('allows no more than the budget of the company', () => {
    const draft = toDraft(budget(cost(1, { budget: every(1000) }), cost(null)));
    expect(Object.keys(draft.departments)).toEqual(['1']);
    expect(checkDraft(draft)).toMatchObject({
      allocated: 12_000,
      unallocated: 38_000,
      valid: true,
    });
    expect(checkDraft({ ...draft, total: '11999.99' })).toMatchObject({
      unallocated: -0.01,
      valid: false,
    });
    expect(checkDraft({ ...draft, total: '' }).valid).toBe(false);
  });

  it('finds amounts below 0, in the year and in a month', () => {
    const departments = {
      1: typeYear('-5'),
      2: typeMonth(typeYear('1200'), 3, '-1'),
      3: typeYear('10'),
    };
    const { wrong, valid } = checkDraft({ total: '5000', departments });
    expect([[...wrong], valid]).toEqual([[1, 2], false]);
  });

  it('proposes the expected costs, also for the total if it is empty', () => {
    const data = budget(
      cost(1, { salaries: every(1001) }),
      cost(2, { salaries: every(300.000000001) }),
      cost(3, { salaries: every(500), isDeleted: true }),
      cost(null, { salaries: every(500) })
    );
    const draft = propose(data, { ...toDraft(data), total: '' });
    expect(draft.departments[1].year).toBe('13200');
    expect(draft.departments[2].year).toBe('3600');
    expect(draft.departments[3].year).toBe('');
    expect(draft.total).toBe('16800');
    expect(propose(data, toDraft(data)).total).toBe('50000');
  });

  it('sends only departments with an amount', () => {
    const data = budget(cost(1, { budget: every(10) }), cost(2));
    expect(toSave(toDraft(data), 3)).toEqual({
      total: 50_000,
      version: 3,
      departments: [{ departmentId: 1, months: every(10) }],
    });
  });
});
