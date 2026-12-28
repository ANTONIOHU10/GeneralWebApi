// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/statistics/workforce-metrics.ts
import {
  WorkforceSplit,
  WorkforceTrend,
  WorkforceTrendGroup,
} from 'app/contracts/employees/workforce-trend.model';

export type MetricId =
  | 'headcount'
  | 'hires'
  | 'leavers'
  | 'turnover'
  | 'leaveDays'
  | 'leavePerPerson'
  | 'salary'
  | 'benefits'
  | 'benefitsPerPerson'
  | 'totalPay'
  | 'endingContracts';

export type ChartType = 'line' | 'area' | 'column' | 'rank' | 'heat' | 'table';

export interface Metric {
  unit: 'number' | 'percent' | 'days' | 'money';
  /** Groups can be added up, so they can be stacked. Ratios and averages cannot */
  additive: boolean;
  /** Only for managers and admins, like the values in the API */
  personal: boolean;
  /** More is worse */
  bad?: boolean;
}

export const METRICS: Record<MetricId, Metric> = {
  headcount: { unit: 'number', additive: true, personal: false },
  hires: { unit: 'number', additive: true, personal: false },
  leavers: { unit: 'number', additive: true, personal: false, bad: true },
  turnover: { unit: 'percent', additive: false, personal: false, bad: true },
  leaveDays: { unit: 'days', additive: true, personal: true },
  leavePerPerson: { unit: 'days', additive: false, personal: true },
  salary: { unit: 'money', additive: false, personal: true },
  benefits: { unit: 'money', additive: true, personal: true },
  benefitsPerPerson: { unit: 'money', additive: false, personal: true },
  totalPay: { unit: 'money', additive: true, personal: true },
  endingContracts: { unit: 'number', additive: true, personal: true },
};
export const METRIC_IDS = Object.keys(METRICS) as MetricId[];
export const CHART_TYPES: ChartType[] = [
  'line',
  'area',
  'column',
  'rank',
  'heat',
  'table',
];
export const SPLITS: WorkforceSplit[] = [
  'None',
  'Department',
  'EmploymentType',
  'City',
  'BenefitType',
];

/** What a chart shows */
export interface ChartSpec {
  metric: MetricId;
  split: WorkforceSplit;
  type: ChartType;
}

/** A month or a quarter: the months in it, counted from the first one of the data */
export interface Bucket {
  year: number;
  /** 1 to 12, or 1 to 4 */
  number: number;
  months: number[];
}

export function canStack({ metric, split }: Omit<ChartSpec, 'type'>): boolean {
  return METRICS[metric].additive || split === 'None';
}

/** The types of benefits only divide the benefits */
export const isSplitAllowed = (
  metric: MetricId,
  split: WorkforceSplit
): boolean => split !== 'BenefitType' || metric === 'benefits';

/** Whether the type can show the metric and the split without misleading */
export function isTypeAllowed(spec: ChartSpec): boolean {
  switch (spec.type) {
    case 'area':
      return METRICS[spec.metric].additive;
    case 'column':
      return canStack(spec);
    default:
      return true;
  }
}

/** The nearest chart that makes sense after one of the choices has changed */
export function fitSpec(spec: ChartSpec): ChartSpec {
  if (!isSplitAllowed(spec.metric, spec.split)) {
    return fitSpec({ ...spec, split: 'None' });
  }
  const comparesGroups = spec.type === 'rank' || spec.type === 'heat';
  return isTypeAllowed(spec) && !(comparesGroups && spec.split === 'None')
    ? spec
    : { ...spec, type: 'line' };
}

/**
 * The last months, or the quarters of the calendar up to the current one.
 * The data has 36 months: 24 can be shown and compared with the year before.
 */
export function getBuckets(
  { firstYear, firstMonth, groups }: WorkforceTrend,
  months: number,
  byQuarter: boolean
): Bucket[] {
  const total = groups[0]?.hires.length ?? 36;
  const start = firstYear * 12 + firstMonth - 1; // Months since the year 0
  const last = start + total - 1;
  const size = byQuarter ? 3 : 1;
  const lastBucket = Math.floor(last / size);

  return Array.from({ length: months / size }, (_, i) => {
    const bucket = lastBucket - months / size + 1 + i;
    const inBucket = Array.from({ length: size }, (_, k) => bucket * size + k);
    return {
      year: Math.floor((bucket * size) / 12),
      number: (bucket % (12 / size)) + 1,
      months: inBucket.filter(month => month <= last).map(m => m - start),
    };
  });
}

export const yearBefore = (months: number[]): number[] =>
  months.map(month => month - 12);

/** All groups as one */
export function combine(groups: WorkforceTrendGroup[]): WorkforceTrendGroup {
  const add = (values: (number[] | null)[]): number[] | null =>
    values.reduce(
      (sum, row) => (sum && row ? sum.map((v, i) => v + row[i]) : (sum ?? row)),
      null
    );
  return {
    name: '',
    rank: 0,
    headcount: add(groups.map(g => g.headcount)) ?? [],
    hires: add(groups.map(g => g.hires)) ?? [],
    leavers: add(groups.map(g => g.leavers)) ?? [],
    leaveDays: add(groups.map(g => g.leaveDays)),
    salarySum: add(groups.map(g => g.salarySum)),
    salaryCount: add(groups.map(g => g.salaryCount)),
    endingContracts: add(groups.map(g => g.endingContracts)),
    benefits: add(groups.map(g => g.benefits)),
  };
}

/**
 * The value of a metric in some months together, null if there is none:
 * the average salary of nobody is not zero
 */
export function measure(
  group: WorkforceTrendGroup,
  metric: MetricId,
  months: number[]
): number | null {
  const sum = (values: number[] | null) =>
    values && months.reduce((total, month) => total + (values[month] ?? 0), 0);
  const last = months[months.length - 1];
  // Between the start and the end of each month
  const staff =
    months.reduce(
      (total, m) => total + group.headcount[m] + group.headcount[m + 1],
      0
    ) /
    (2 * months.length);

  switch (metric) {
    case 'headcount':
      return group.headcount[last + 1] ?? null;
    case 'salary': {
      const people = group.salaryCount?.[last];
      return people && group.salarySum ? group.salarySum[last] / people : null;
    }
    case 'turnover':
      return staff ? sum(group.leavers)! / staff : null;
    case 'leavePerPerson': {
      const days = sum(group.leaveDays);
      return staff && days !== null ? days / staff : null;
    }
    case 'benefitsPerPerson': {
      const amount = sum(group.benefits);
      return staff && amount !== null ? amount / staff : null;
    }
    case 'totalPay': {
      // Salaries are for a year
      const salaries = sum(group.salarySum);
      const benefits = sum(group.benefits);
      return salaries === null || benefits === null
        ? null
        : salaries / 12 + benefits;
    }
    default:
      return sum(group[metric]);
  }
}
