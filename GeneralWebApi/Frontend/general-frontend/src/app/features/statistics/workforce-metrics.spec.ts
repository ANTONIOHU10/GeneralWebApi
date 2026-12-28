import {
  WorkforceTrend,
  WorkforceTrendGroup,
} from 'app/contracts/employees/workforce-trend.model';
import {
  ChartSpec,
  combine,
  fitSpec,
  getBuckets,
  measure,
  yearBefore,
} from './workforce-metrics';

const zeros = () => Array<number>(36).fill(0);

/** Ten employees all the time, without any changes */
const newGroup = (
  change: Partial<WorkforceTrendGroup> = {}
): WorkforceTrendGroup => ({
  name: 'Group',
  rank: 0,
  headcount: Array<number>(37).fill(10),
  hires: zeros(),
  leavers: zeros(),
  leaveDays: zeros(),
  salarySum: zeros(),
  salaryCount: zeros(),
  endingContracts: zeros(),
  benefits: zeros(),
  ...change,
});

/** From January 2024 to December 2026, or the months after */
const newTrend = (firstYear = 2024, firstMonth = 1): WorkforceTrend => ({
  generatedAt: '2026-12-28T10:00:00Z',
  firstYear,
  firstMonth,
  salaryCurrency: 'EUR',
  groups: [newGroup()],
});

const withValues = (values: Record<number, number>) =>
  zeros().map((zero, i) => values[i] ?? zero);

describe('getBuckets', () => {
  it('ends with the current month', () => {
    const buckets = getBuckets(newTrend(), 12, false);
    expect(buckets).toHaveLength(12);
    expect(buckets[0]).toEqual({ year: 2026, number: 1, months: [24] });
    expect(buckets[11]).toEqual({ year: 2026, number: 12, months: [35] });
  });

  it('ends with the current quarter, of which only some months may be there', () => {
    // March 2024 to February 2027
    const buckets = getBuckets(newTrend(2024, 3), 12, true);
    expect(buckets).toHaveLength(4);
    expect(buckets[0]).toEqual({ year: 2026, number: 2, months: [25, 26, 27] });
    expect(buckets[3]).toEqual({ year: 2027, number: 1, months: [34, 35] });
  });

  it.each([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12])(
    'has the year before for 24 months when the data starts in month %i',
    firstMonth => {
      for (const byQuarter of [false, true]) {
        const months = getBuckets(
          newTrend(2024, firstMonth),
          24,
          byQuarter
        ).flatMap(bucket => bucket.months);
        expect(Math.min(...yearBefore(months))).toBeGreaterThanOrEqual(0);
        expect(Math.max(...months)).toBe(35);
      }
    }
  );
});

describe('measure', () => {
  it('takes the headcount at the end and adds up the hires', () => {
    const headcount = Array<number>(37).fill(10);
    headcount[36] = 13; // At the end of the last month
    const group = newGroup({ headcount, hires: withValues({ 34: 1, 35: 4 }) });
    expect(measure(group, 'headcount', [34, 35])).toBe(13);
    expect(measure(group, 'hires', [34, 35])).toBe(5);
  });

  it('divides by the average number of employees', () => {
    // 10 before the first month, 20 at its end and after it: 15 and 20 on average
    const headcount = Array<number>(37).fill(20);
    headcount[0] = 10;
    const group = newGroup({
      headcount,
      leavers: withValues({ 0: 7 }),
      leaveDays: withValues({ 1: 35 }),
    });
    expect(measure(group, 'turnover', [0, 1])).toBeCloseTo(7 / 17.5);
    expect(measure(group, 'leavePerPerson', [0, 1])).toBeCloseTo(2);
  });

  it('has no average without employees or salaries', () => {
    const empty = newGroup({ headcount: Array<number>(37).fill(0) });
    expect(measure(empty, 'turnover', [35])).toBeNull();
    expect(measure(empty, 'salary', [35])).toBeNull();
    expect(measure(empty, 'headcount', [35])).toBe(0);
  });

  it('has no value for what the user may not see', () => {
    const group = newGroup({
      leaveDays: null,
      salarySum: null,
      salaryCount: null,
      endingContracts: null,
    });
    for (const metric of [
      'leaveDays',
      'leavePerPerson',
      'salary',
      'endingContracts',
    ] as const) {
      expect(measure(group, metric, [35])).toBeNull();
      expect(measure(combine([group, group]), metric, [35])).toBeNull();
    }
  });
});

describe('combine', () => {
  it('weighs averages by the number of employees', () => {
    const few = newGroup({
      salarySum: withValues({ 35: 100_000 }),
      salaryCount: withValues({ 35: 1 }),
    });
    const many = newGroup({
      salarySum: withValues({ 35: 90_000 }),
      salaryCount: withValues({ 35: 3 }),
    });
    const all = combine([few, many]);
    expect(measure(all, 'salary', [35])).toBe(47_500); // Not 65,000
    expect(measure(all, 'headcount', [35])).toBe(20);
  });
});

describe('pay', () => {
  const group = newGroup({
    salarySum: withValues({ 34: 120_000, 35: 240_000 }),
    benefits: withValues({ 34: 500, 35: 1_500 }),
  });

  it('adds a twelfth of the yearly salaries for each month', () => {
    expect(measure(group, 'totalPay', [35])).toBe(21_500);
    expect(measure(group, 'totalPay', [34, 35])).toBe(32_000);
    expect(measure(group, 'benefitsPerPerson', [34, 35])).toBe(200);
  });

  it('is unknown for those who may not see it', () => {
    const hidden = newGroup({ salarySum: null, benefits: null });
    expect(measure(hidden, 'totalPay', [35])).toBeNull();
    expect(measure(hidden, 'benefitsPerPerson', [35])).toBeNull();
  });
});

describe('fitSpec', () => {
  it('divides only the benefits by their type', () => {
    const spec = { split: 'BenefitType', type: 'rank' } as const;
    expect(fitSpec({ ...spec, metric: 'benefits' }).split).toBe('BenefitType');
    expect(fitSpec({ ...spec, metric: 'hires' })).toEqual({
      metric: 'hires',
      split: 'None',
      type: 'line',
    });
  });

  it.each<ChartSpec>([
    { metric: 'turnover', split: 'None', type: 'area' },
    { metric: 'salary', split: 'Department', type: 'column' },
    { metric: 'hires', split: 'None', type: 'rank' },
  ])('replaces a chart that makes no sense: $metric $split $type', spec => {
    expect(fitSpec(spec)).toEqual({ ...spec, type: 'line' });
  });

  it.each<ChartSpec>([
    { metric: 'turnover', split: 'None', type: 'column' },
    { metric: 'hires', split: 'Department', type: 'area' },
    { metric: 'salary', split: 'City', type: 'heat' },
  ])('keeps the others: $metric $split $type', spec => {
    expect(fitSpec(spec)).toEqual(spec);
  });
});
