// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/statistics/statistics-chart/statistics-chart.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  input,
  signal,
} from '@angular/core';
import { getTicks } from '../chart-scale';

export interface ChartSeries {
  name: string;
  /** A CSS color */
  color: string;
  /** For something to compare with, such as the year before */
  dashed?: boolean;
  /** All groups that are not shown on their own */
  isOthers?: boolean;
  /** One per bucket, null if there is nothing to show */
  values: (number | null)[];
  /** All buckets together, for the ranking */
  total: number | null;
}

export interface ChartData {
  type: 'line' | 'area' | 'column' | 'rank' | 'heat';
  /** Says what the chart shows to those who cannot see it */
  label: string;
  buckets: { short: string; full: string }[];
  series: ChartSeries[];
  /** Things that are counted: no steps such as 2.5 on the axis */
  whole: boolean;
  sumLabel: string;
  format: (value: number | null) => string;
  /** Shorter, for the axis and the cells */
  formatAxis: (value: number) => string;
}

/**
 * Draws lines, stacked areas and columns, a ranking or a heat map. The shapes are
 * drawn in percent, so that the chart fills any width without being measured.
 */
@Component({
  selector: 'app-statistics-chart',
  standalone: true,
  templateUrl: './statistics-chart.component.html',
  styleUrls: ['./statistics-chart.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatisticsChartComponent {
  chart = input.required<ChartData>();
  /** For the cards of the board */
  small = input(false);

  /** The bucket under the pointer or chosen with the arrow keys */
  active = signal<number | null>(null);

  plot = computed(() => {
    const { type, buckets, series, whole, formatAxis } = this.chart();
    const stacked = type !== 'line';
    const count = buckets.length;

    // Each series stands on those before it
    const base = buckets.map(() => 0);
    const shapes = series.map(({ name, color, dashed, values }) => {
      const from = [...base];
      const to = values.map((value, i) =>
        stacked ? (base[i] += value ?? 0) : value
      );
      return { name, color, dashed, from, to };
    });
    const ticks = getTicks(
      shapes.flatMap(({ to }) => to.filter(value => value !== null)),
      { fromZero: stacked, whole }
    );
    const [low, high] = [ticks[0], ticks[ticks.length - 1]];
    const x = (i: number) => ((i + 0.5) / count) * 100;
    const y = (value: number) => ((value - low) / (high - low)) * 100;
    // With too many columns only some have a label
    const every = Math.ceil(count / (this.small() ? 6 : 12));

    return {
      ticks: ticks.map(value => ({ y: y(value), label: formatAxis(value) })),
      labels: buckets
        .map(({ short }, i) => ({ x: x(i), label: short }))
        .filter((_, i) => i % every === 0),
      width: 62 / count,
      columns:
        type === 'column'
          ? shapes.flatMap(({ color, from, to }, row) =>
              to.flatMap((value, i) =>
                value! > from[i]
                  ? {
                      key: `${row}-${i}`,
                      color,
                      x: x(i),
                      bottom: y(from[i]),
                      height: y(value!) - y(from[i]),
                      isTop: value === base[i],
                    }
                  : []
              )
            )
          : [],
      lines:
        type === 'column'
          ? []
          : shapes.map(({ name, color, dashed, from, to }) => {
              const line = getPath(to, x, y);
              const last = to[count - 1];
              return {
                name,
                color,
                dashed,
                line,
                area: stacked
                  ? `${line}${getPath(from, x, y, true)}Z`
                  : undefined,
                end:
                  last === null || dashed
                    ? null
                    : { x: x(count - 1), y: y(last) },
              };
            }),
    };
  });

  tip = computed(() => {
    const i = this.active();
    const { type, buckets, series, sumLabel, format } = this.chart();
    if (i === null || i >= buckets.length || !series.length) return null;

    const rows = series.map(({ name, color, values }) => ({
      name,
      color,
      value: format(values[i]),
    }));
    if (type !== 'line' && series.length > 1) {
      const sum = series.reduce((all, { values }) => all + (values[i] ?? 0), 0);
      rows.push({ name: sumLabel, color: 'transparent', value: format(sum) });
    }
    const x = ((i + 0.5) / buckets.length) * 100;
    return { title: buckets[i].full, rows, x, isLeft: x > 50 };
  });

  ranking = computed(() => {
    const { series, format } = this.chart();
    // The others are many groups together, which is no place in a ranking
    const rows = [...series].sort(
      (a, b) =>
        Number(!!a.isOthers) - Number(!!b.isOthers) ||
        (b.total ?? -1) - (a.total ?? -1)
    );
    const most = Math.max(...rows.map(({ total }) => total ?? 0)) || 1;
    return rows.map(({ name, total, isOthers }) => ({
      name,
      isOthers,
      value: format(total),
      width: ((total ?? 0) / most) * 100,
    }));
  });

  heat = computed(() => {
    const { buckets, series, format, formatAxis } = this.chart();
    // The others would make all groups look the same: they have numbers but no color
    const values = series
      .filter(({ isOthers }) => !isOthers)
      .flatMap(row => row.values)
      .filter(value => value !== null);
    const [low, high] = values.length
      ? [Math.min(...values), Math.max(...values)]
      : [0, 0];
    const withText = !this.small() && buckets.length <= 12;
    const every = Math.ceil(buckets.length / (this.small() ? 6 : 12));
    return {
      low: format(low),
      high: format(high),
      // Numbers need more room than colors. On a phone the map scrolls
      cell: withText ? '3.5rem' : this.small() ? '0' : '1.5rem',
      labels: buckets.map(({ short }, i) => (i % every === 0 ? short : '')),
      rows: series.map(({ name, values, isOthers }) => ({
        name,
        cells: values.map((value, i) => {
          const isColored = value !== null && !isOthers;
          const share = isColored ? (value - low) / (high - low || 1) : 0;
          return {
            title: `${name}, ${buckets[i].full}: ${format(value)}`,
            text: withText && value !== null ? formatAxis(value) : '',
            share: isColored ? 12 + share * 88 : 0,
            isStrong: share > 0.68,
          };
        }),
      })),
    };
  });

  onMove(event: PointerEvent): void {
    const { left, width } = (
      event.currentTarget as HTMLElement
    ).getBoundingClientRect();
    const count = this.chart().buckets.length;
    const i = Math.floor(((event.clientX - left) / width) * count);
    this.active.set(Math.max(0, Math.min(count - 1, i)));
  }

  onKey(event: KeyboardEvent): void {
    const last = this.chart().buckets.length - 1;
    const i = this.active() ?? last;
    const next = {
      ArrowLeft: Math.max(0, i - 1),
      ArrowRight: Math.min(last, i + 1),
      Home: 0,
      End: last,
    }[event.key];
    if (next === undefined) return;
    event.preventDefault();
    this.active.set(next);
  }
}

/** Path through the points in percent, from the top. A missing value breaks the line */
function getPath(
  values: (number | null)[],
  x: (i: number) => number,
  y: (value: number) => number,
  backwards = false
): string {
  const points = values.map((value, i) =>
    value === null ? null : `${x(i).toFixed(2)} ${(100 - y(value)).toFixed(2)}`
  );
  if (backwards) points.reverse();
  return points
    .map((point, i) =>
      point === null
        ? ''
        : `${!backwards && (i === 0 || points[i - 1] === null) ? 'M' : 'L'}${point}`
    )
    .join('');
}
