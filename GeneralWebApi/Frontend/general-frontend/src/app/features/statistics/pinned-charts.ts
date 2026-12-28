// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/statistics/pinned-charts.ts
import {
  CHART_TYPES,
  ChartSpec,
  METRICS,
  SPLITS,
  fitSpec,
} from './workforce-metrics';

const DEFAULT_CHARTS: ChartSpec[] = [
  { metric: 'headcount', split: 'Department', type: 'area' },
  { metric: 'turnover', split: 'Department', type: 'rank' },
  { metric: 'leaveDays', split: 'None', type: 'column' },
  { metric: 'hires', split: 'EmploymentType', type: 'line' },
];

export const isSameChart = (a: ChartSpec, b: ChartSpec): boolean =>
  a.metric === b.metric && a.split === b.split && a.type === b.type;

/** Whether the user may see it: cities, types of benefits and some metrics are only for managers and admins */
export const isVisible = (
  { metric, split }: Pick<ChartSpec, 'metric' | 'split'>,
  canSeePersonal: boolean
): boolean =>
  canSeePersonal ||
  (!METRICS[metric].personal && split !== 'City' && split !== 'BenefitType');

/**
 * The charts that a user has put on the board, kept in the browser.
 * They are only choices: no figures are stored.
 */
export function loadCharts(
  userId: string,
  canSeePersonal: boolean
): ChartSpec[] {
  let stored: unknown = null;
  try {
    stored = JSON.parse(localStorage.getItem(getKey(userId)) ?? 'null');
  } catch {
    // Not readable: start with the default
  }
  return (Array.isArray(stored) ? stored : DEFAULT_CHARTS)
    .filter(isChart)
    .map(fitSpec)
    .filter(chart => isVisible(chart, canSeePersonal));
}

export function saveCharts(userId: string, charts: ChartSpec[]): void {
  localStorage.setItem(getKey(userId), JSON.stringify(charts));
}

const getKey = (userId: string) => `statistics_board_${userId}`;

/** An older version may have stored something that does not exist anymore */
function isChart(value: unknown): value is ChartSpec {
  const chart = value as ChartSpec | null;
  return (
    !!chart &&
    Object.hasOwn(METRICS, chart.metric) &&
    SPLITS.includes(chart.split) &&
    CHART_TYPES.includes(chart.type) &&
    chart.type !== 'table'
  );
}
