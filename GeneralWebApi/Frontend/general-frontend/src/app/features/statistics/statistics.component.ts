// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/statistics/statistics.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Observable, Subject, combineLatest, forkJoin, of } from 'rxjs';
import { catchError, map, startWith, switchMap, tap } from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../Shared/components/base';
import { loadFilterOptions } from '../../Shared/utils/filter-options';
import { createTranslator } from '../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { DepartmentService } from '@core/services/department.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import {
  WorkforceSplit,
  WorkforceTrend,
  WorkforceTrendGroup,
} from 'app/contracts/employees/workforce-trend.model';
import { getBenefitName } from '../employees/employee-benefits/benefit-values';
import { getEmploymentTypeLabelKey } from '../employees/employee-status';
import {
  isSameChart,
  isVisible,
  loadCharts,
  saveCharts,
} from './pinned-charts';
import {
  ChartData,
  StatisticsChartComponent,
} from './statistics-chart/statistics-chart.component';
import {
  CHART_TYPES,
  ChartSpec,
  ChartType,
  METRICS,
  METRIC_IDS,
  MetricId,
  SPLITS,
  combine,
  fitSpec,
  getBuckets,
  isSplitAllowed,
  isTypeAllowed,
  measure,
  yearBefore,
} from './workforce-metrics';

const TYPE_ICONS: Record<ChartType, string> = {
  line: 'show_chart',
  area: 'area_chart',
  column: 'bar_chart',
  rank: 'sort',
  heat: 'grid_view',
  table: 'table_rows',
};

/**
 * Figures over time: choose a metric, how to split it and how to draw it.
 * The API sends sums by month, so only the filters and a new split ask it again.
 */
@Component({
  selector: 'app-statistics',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    StatisticsChartComponent,
  ],
  templateUrl: './statistics.component.html',
  styleUrls: ['./statistics.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatisticsComponent {
  private employeeService = inject(EmployeeService);
  private departmentService = inject(DepartmentService);
  private localeService = inject(LocaleService);
  private authService = inject(AuthService);
  protected t = createTranslator();

  private readonly userId = this.authService.getUserFromToken()?.id ?? '';
  // Same rule as the API
  protected readonly canSeePersonal = this.authService
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  // Filters
  months = signal(12);
  byQuarter = signal(false);
  departmentId = signal<number | null>(null);
  city = signal('');

  // The large chart
  spec = signal<ChartSpec>({
    metric: 'headcount',
    split: 'None',
    type: 'line',
  });
  compare = signal(true);
  private hidden = signal<ReadonlySet<string>>(new Set());

  // The board
  private pins = signal(loadCharts(this.userId, this.canSeePersonal));

  // Data, one answer for each split in use
  private trends = signal<Partial<Record<WorkforceSplit, WorkforceTrend>>>({});
  private retry$ = new Subject<void>();
  loading = signal(true);
  error = signal<string | null>(null);

  departmentOptions = signal<SelectOption[]>([]);
  departmentSearch$ = new Subject<string>();
  private cities = signal<string[]>([]);

  monthOptions = computed<SelectOption[]>(() =>
    [6, 12, 24].map(count => ({
      value: count,
      label: this.t('statistics.lastMonths', { count }),
    }))
  );
  grainOptions = computed<SelectOption[]>(() => [
    { value: false, label: this.t('statistics.byMonth') },
    { value: true, label: this.t('statistics.byQuarter') },
  ]);
  cityOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('statistics.allCities') },
    ...this.cities().map(value => ({ value, label: value })),
  ]);
  splitOptions = computed<SelectOption[]>(() =>
    SPLITS.filter(
      split =>
        isSplitAllowed(this.spec().metric, split) &&
        isVisible({ metric: this.spec().metric, split }, this.canSeePersonal)
    ).map(value => ({ value, label: this.t(`statistics.splits.${value}`) }))
  );

  /** Any answer with all metrics: together they have the same months and sums */
  private current = computed(() => {
    const trends = this.trends();
    const split = [this.spec().split, ...SPLITS].find(
      split => split !== 'BenefitType' && trends[split]
    );
    return split && trends[split];
  });
  private buckets = computed(() => {
    const trend = this.current();
    return trend ? getBuckets(trend, this.months(), this.byQuarter()) : [];
  });
  private bucketNames = computed(() =>
    this.buckets().map(({ year, number }, i) => {
      if (this.byQuarter()) {
        const name = this.t('statistics.quarter', { quarter: number, year });
        return { short: name, full: name };
      }
      const month = (options: Intl.DateTimeFormatOptions) =>
        new Date(year, number - 1, 1).toLocaleDateString(
          this.localeService.getLocaleCode(),
          options
        );
      return {
        short: month({
          month: 'short',
          // The year where it starts
          year: i === 0 || number === 1 ? '2-digit' : undefined,
        }),
        full: month({ month: 'long', year: 'numeric' }),
      };
    })
  );
  private allMonths = computed(() => this.buckets().flatMap(b => b.months));

  updatedText = computed(() => {
    const trend = this.current();
    return trend
      ? this.t('statistics.updated', {
          time: this.localeService.formatDateTime(trend.generatedAt),
        })
      : '';
  });

  tiles = computed(() => {
    const trend = this.current();
    if (!trend) return [];
    const all = combine(trend.groups);
    const months = this.allMonths();
    const lastYear = getBuckets(trend, 12, false).map(b => b.months);

    return METRIC_IDS.filter(metric => this.isVisible(metric)).map(id => {
      const now = measure(all, id, months);
      const before = measure(all, id, yearBefore(months));
      const change = now !== null && before !== null ? now - before : 0;
      return {
        id,
        name: this.t(`statistics.metrics.${id}`),
        value: this.format(id, now),
        change: this.formatChange(id, now, before),
        // Only where more is clearly worse; it is not known whether more hires are good
        tone: METRICS[id].bad && change ? (change > 0 ? 'bad' : 'good') : '',
        spark: getSparkline(lastYear.map(m => measure(all, id, m) ?? 0)),
      };
    });
  });

  types = computed(() =>
    CHART_TYPES.map(type => {
      const allowed = isTypeAllowed({ ...this.spec(), type });
      const name = this.t(`statistics.types.${type}`);
      return {
        type,
        name,
        icon: TYPE_ICONS[type],
        allowed,
        title: allowed ? name : this.t('statistics.notAdditive'),
      };
    })
  );
  canCompare = computed(
    () => this.spec().type === 'line' && this.spec().split === 'None'
  );

  title = computed(() => this.getTitle(this.spec()));
  note = computed(() => this.t(`statistics.notes.${this.spec().metric}`));
  chart = computed(() =>
    this.getChart(
      this.spec(),
      this.hidden(),
      this.canCompare() && this.compare()
    )
  );
  legend = computed(() => {
    const { split, type } = this.spec();
    if (split === 'None' || type === 'rank' || type === 'heat') return [];
    return this.getGroups(split).map(group => {
      const key = getKey(split, group.name, group.isOthers);
      return { ...group, key, isHidden: this.hidden().has(key) };
    });
  });

  table = computed(() => {
    const { metric, split, type } = this.spec();
    const trend = this.trends()[split];
    if (type !== 'table' || !trend) return null;

    const months = this.allMonths();
    const getCells = (group: WorkforceTrendGroup) => {
      const now = measure(group, metric, months);
      return [
        ...this.buckets().map(b =>
          this.formatShort(metric, measure(group, metric, b.months))
        ),
        this.format(metric, now),
        this.formatChange(
          metric,
          now,
          measure(group, metric, yearBefore(months))
        ),
      ];
    };
    return {
      firstColumn: this.t(`statistics.splits.${split}`),
      columns: [
        ...this.bucketNames().map(({ short }) => short),
        this.t('statistics.wholePeriod'),
        this.t('statistics.change'),
      ],
      rows:
        split === 'None'
          ? []
          : this.getGroups(split).map(({ name, group }) => ({
              name,
              cells: getCells(group),
            })),
      total: getCells(combine(trend.groups)),
    };
  });

  isPinned = computed(() => this.pins().some(p => isSameChart(p, this.spec())));
  board = computed(() =>
    this.pins().map(spec => ({
      spec,
      title: this.getTitle(spec),
      chart: this.getChart(spec),
      legend:
        spec.split === 'None' || spec.type === 'rank' || spec.type === 'heat'
          ? []
          : this.getGroups(spec.split),
    }))
  );

  constructor() {
    const destroyRef = inject(DestroyRef);
    const destroy$ = new Subject<void>();
    destroyRef.onDestroy(() => destroy$.next());

    // Ask again only when the filters or the splits in use change
    const request = computed(() =>
      JSON.stringify({
        departmentId: this.departmentId() ?? undefined,
        city: this.city() || undefined,
        splits: [
          ...new Set(
            [this.spec(), ...this.pins()]
              .map(({ split }) => split)
              // The metrics above need one that has all of them
              .flatMap(split =>
                split === 'BenefitType' ? [split, 'None'] : [split]
              )
          ),
        ].sort(),
      })
    );
    combineLatest([toObservable(request), this.retry$.pipe(startWith(null))])
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set(null);
        }),
        switchMap(([json]) => this.load(json)),
        takeUntilDestroyed()
      )
      .subscribe(trends => {
        if (trends) this.trends.set(trends);
        this.loading.set(false);
      });

    loadFilterOptions({
      search$: this.departmentSearch$,
      find: searchTerm =>
        this.departmentService
          .getDepartments({ searchTerm, pageNumber: 1, pageSize: 100 })
          .pipe(
            map(({ data }) =>
              (data ?? []).map(d => ({ value: Number(d.id), label: d.name }))
            )
          ),
      allLabel: () => this.t('employees.filters.allDepartments'),
      options: this.departmentOptions,
      selectedId: this.departmentId,
      destroy$,
    });
    if (this.canSeePersonal) {
      // Without them only this filter is missing
      this.employeeService
        .getStatistics()
        .pipe(
          catchError(() => of(null)),
          takeUntilDestroyed()
        )
        .subscribe(data =>
          this.cities.set(
            (data?.personal?.cities ?? []).map(c => c.name).filter(Boolean)
          )
        );
    }
  }

  setMetric(metric: MetricId): void {
    this.change({ metric });
  }

  setSplit(split: WorkforceSplit): void {
    this.change({ split });
  }

  setType(type: ChartType): void {
    // These compare groups
    const needsSplit =
      (type === 'rank' || type === 'heat') && this.spec().split === 'None';
    this.change(needsSplit ? { type, split: 'Department' } : { type });
  }

  toggleSeries(key: string): void {
    this.hidden.update(hidden => {
      const next = new Set(hidden);
      if (!next.delete(key)) next.add(key);
      return next;
    });
  }

  pin(): void {
    this.setPins([this.spec(), ...this.pins()]);
  }

  unpin(spec: ChartSpec): void {
    this.setPins(this.pins().filter(pin => pin !== spec));
  }

  open(spec: ChartSpec): void {
    this.spec.set(spec);
    document.getElementById('statistics-chart')?.scrollIntoView({
      behavior: matchMedia('(prefers-reduced-motion: reduce)').matches
        ? 'auto'
        : 'smooth',
      block: 'nearest',
    });
  }

  retry(): void {
    this.retry$.next();
  }

  private change(change: Partial<ChartSpec>): void {
    this.spec.update(spec => fitSpec({ ...spec, ...change }));
  }

  private setPins(pins: ChartSpec[]): void {
    this.pins.set(pins);
    saveCharts(this.userId, pins);
  }

  private isVisible(metric: MetricId): boolean {
    return isVisible({ metric, split: 'None' }, this.canSeePersonal);
  }

  private load(
    json: string
  ): Observable<Partial<Record<WorkforceSplit, WorkforceTrend>> | null> {
    const { splits, ...filter } = JSON.parse(json) as {
      splits: WorkforceSplit[];
      departmentId?: number;
      city?: string;
    };
    return forkJoin(
      Object.fromEntries(
        splits.map(split => [
          split,
          this.employeeService.getWorkforceTrend({ ...filter, split }),
        ])
      )
    ).pipe(
      catchError((error: Error) => {
        this.error.set(error.message || this.t('statistics.loadFailed'));
        return of(null);
      })
    );
  }

  private getTitle({ metric, split }: ChartSpec): string {
    const name = this.t(`statistics.metrics.${metric}`);
    return split === 'None'
      ? name
      : `${name} · ${this.t(`statistics.splits.${split}`)}`;
  }

  /** The groups of a split with their name and their color */
  private getGroups(split: WorkforceSplit) {
    return (this.trends()[split]?.groups ?? []).map(group => {
      const isOthers = group.rank === null;
      const name =
        split === 'BenefitType'
          ? getBenefitName(this.t, group.name, group.name)
          : split === 'EmploymentType' && group.name
            ? this.t(getEmploymentTypeLabelKey(group.name))
            : group.name;
      return {
        group,
        isOthers,
        name: isOthers
          ? this.t('statistics.others')
          : name || this.t('employees.reports.notSpecified'),
        color: isOthers
          ? 'var(--chart-others)'
          : `var(--chart-${group.rank! + 1})`,
      };
    });
  }

  /** Null for the table and until the data is there */
  private getChart(
    { metric, split, type }: ChartSpec,
    hidden: ReadonlySet<string> = new Set(),
    compare = false
  ): ChartData | null {
    const trend = this.trends()[split];
    if (type === 'table' || !trend) return null;

    const months = this.allMonths();
    const buckets = this.buckets();
    const groups =
      split === 'None'
        ? [
            {
              group: combine(trend.groups),
              name: this.t(`statistics.metrics.${metric}`),
              color: 'var(--chart-1)',
              isOthers: false,
            },
          ]
        : this.getGroups(split).filter(
            ({ name, isOthers }) =>
              type === 'rank' ||
              type === 'heat' ||
              !hidden.has(getKey(split, name, isOthers))
          );
    const series: ChartData['series'] = groups.map(
      ({ group, name, color, isOthers }) => ({
        name,
        color,
        isOthers,
        values: buckets.map(b => measure(group, metric, b.months)),
        total: measure(group, metric, months),
      })
    );
    if (compare) {
      series.push({
        name: this.t('statistics.yearBefore'),
        color: 'var(--text-tertiary)',
        dashed: true,
        values: buckets.map(b =>
          measure(groups[0].group, metric, yearBefore(b.months))
        ),
        total: null,
      });
    }
    return {
      type,
      label: this.getTitle({ metric, split, type }),
      buckets: this.bucketNames(),
      series,
      whole: METRICS[metric].unit === 'number',
      sumLabel: this.t('statistics.total'),
      format: value => this.format(metric, value),
      formatAxis: value => this.formatShort(metric, value),
    };
  }

  private format(metric: MetricId, value: number | null): string {
    if (value === null) return '–';
    switch (METRICS[metric].unit) {
      case 'percent':
        return this.localeService.formatNumber(value, {
          style: 'percent',
          minimumFractionDigits: 1,
          maximumFractionDigits: 1,
        });
      case 'days':
        return this.localeService.formatNumber(value, {
          style: 'unit',
          unit: 'day',
          unitDisplay: 'long',
          maximumFractionDigits: 1,
        });
      case 'money':
        return this.formatShort(metric, value);
      default:
        return this.localeService.formatNumber(value);
    }
  }

  /** Without the unit where the title says it */
  private formatShort(metric: MetricId, value: number | null): string {
    if (value === null) return '–';
    switch (METRICS[metric].unit) {
      case 'percent':
        return this.localeService.formatNumber(value, {
          style: 'percent',
          maximumFractionDigits: 1,
        });
      case 'money':
        return this.localeService.formatNumber(value, {
          style: 'currency',
          currency: this.current()?.salaryCurrency || 'EUR',
          maximumFractionDigits: 0,
        });
      default:
        return this.localeService.formatNumber(value, {
          maximumFractionDigits: 1,
        });
    }
  }

  /** Compared with the same months a year before. Percentages change by points */
  private formatChange(
    metric: MetricId,
    now: number | null,
    before: number | null
  ): string {
    if (now === null || !before) return '–';
    const isPercent = METRICS[metric].unit === 'percent';
    const value = this.localeService.formatNumber(
      isPercent ? (now - before) * 100 : now / before - 1,
      {
        style: isPercent ? 'decimal' : 'percent',
        maximumFractionDigits: 1,
        signDisplay: 'exceptZero',
      }
    );
    return isPercent ? this.t('statistics.points', { value }) : value;
  }
}

/** Hidden series are kept by name: a filter may leave out other groups */
const getKey = (split: WorkforceSplit, name: string, isOthers: boolean) =>
  `${split}:${isOthers}:${name}`;

/** Path in a box of 72 x 26 */
function getSparkline(values: number[]): string {
  const low = Math.min(...values);
  const range = Math.max(...values) - low || 1;
  return values
    .map((value, i) => {
      const x = 1 + (i * 70) / (values.length - 1);
      const y = 24 - ((value - low) / range) * 22;
      return `${i ? 'L' : 'M'}${x.toFixed(1)} ${y.toFixed(1)}`;
    })
    .join('');
}
