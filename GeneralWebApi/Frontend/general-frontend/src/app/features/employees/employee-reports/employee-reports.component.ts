// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-reports/employee-reports.component.ts
import {
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  EmployeeStatistics,
  NamedCount,
} from 'app/contracts/employees/employee.model';
import {
  BaseErrorComponent,
  BaseLoadingComponent,
  BaseSelectComponent,
  BaseTableComponent,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import {
  getEmploymentTypeLabelKey,
  getStatusLabelKey,
} from '../employee-status';

interface Card {
  labelKey: string;
  value: string;
  note?: string;
}

interface Section {
  titleKey: string;
  rows: { label: string; count: string; share?: string }[];
}

/**
 * Figures about all employees. They are calculated by the backend: the page
 * never loads the employees themselves.
 */
@Component({
  selector: 'app-employee-reports',
  standalone: true,
  imports: [
    FormsModule,
    NgTemplateOutlet,
    BaseErrorComponent,
    BaseLoadingComponent,
    BaseSelectComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-reports.component.html',
  styleUrls: ['./employee-reports.component.scss'],
})
export class EmployeeReportsComponent implements OnInit {
  private employeeService = inject(EmployeeService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  // Texts and numbers follow the language
  private textsLoaded = toSignal(
    this.translationService.getTranslationsLoaded$()
  );

  statistics = signal<EmployeeStatistics | null>(null);
  error = signal<string | null>(null);
  currency = signal('');

  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false,
    showPagination: false,
    showSearch: false,
    showActions: false,
  };

  generatedText = computed(() =>
    this.t('generated', {
      time: this.localeService.formatDateTime(
        this.statistics()?.generatedAt ?? ''
      ),
    })
  );

  cards = computed<Card[]>(() => {
    const data = this.statistics();
    if (!data) return [];

    const active = data.statuses.find(({ name }) => name === 'Active')?.count;
    const ofAll = (count: number) =>
      this.t('ofAll', { share: this.share(count, data.total) });
    const cards: Card[] = [
      { labelKey: 'total', value: this.number(data.total) },
      {
        labelKey: 'active',
        value: this.number(active ?? 0),
        note: ofAll(active ?? 0),
      },
      {
        labelKey: 'managers',
        value: this.number(data.managers),
        note: ofAll(data.managers),
      },
      { labelKey: 'departments', value: this.number(data.departmentCount) },
      {
        labelKey: 'tenure',
        value: this.number(data.averageTenureYears, {
          style: 'unit',
          unit: 'year',
          unitDisplay: 'long',
        }),
        note: this.t('tenureNote'),
      },
    ];
    if (data.personal) {
      cards.push({
        labelKey: 'expiring',
        value: this.number(data.personal.expiringContracts),
        note: this.t('expiringNote'),
      });
    }
    return cards;
  });

  sections = computed<Section[]>(() => {
    const data = this.statistics();
    if (!data) return [];

    const section = (
      titleKey: string,
      rows: NamedCount[],
      label = (name: string) => name,
      total = data.total
    ): Section => ({
      titleKey,
      rows: rows.map(({ name, count }) => ({
        label: name ? label(name) : this.t('notSpecified'),
        count: this.number(count),
        share: this.share(count, total),
      })),
    });
    const text = (key: string) => this.translationService.translate(key);
    const personal = data.personal;
    const contracts = personal?.contractTypes ?? [];

    return [
      section('byStatus', data.statuses, name => text(getStatusLabelKey(name))),
      section('byType', data.employmentTypes, name =>
        text(getEmploymentTypeLabelKey(name))
      ),
      section('byHours', data.workingHours, count =>
        this.t('hours', { count })
      ),
      section('topDepartments', data.departments),
      section('topPositions', data.positions),
      {
        titleKey: 'hires',
        rows: data.hiresByMonth.map(({ year, month, count }) => ({
          label: new Date(year, month - 1, 1).toLocaleDateString(
            this.localeService.getLocaleCode(),
            { month: 'long', year: 'numeric' }
          ),
          count: this.number(count),
        })),
      },
      ...(personal
        ? [
            section('topCities', personal.cities),
            section('topCountries', personal.countries),
            section(
              'contractTypes',
              contracts,
              name => text(getContractTypeLabelKey(name)),
              contracts.reduce((sum, { count }) => sum + count, 0)
            ),
          ]
        : []),
    ].filter(({ rows }) => rows.length);
  });

  currencyOptions = computed(() =>
    (this.statistics()?.personal?.salaries ?? []).map(({ currency }) => ({
      value: currency,
      label: currency || this.t('notSpecified'),
    }))
  );

  /** Salaries in the chosen currency */
  salary = computed(() => {
    const data = this.statistics()?.personal?.salaries.find(
      ({ currency }) => currency === this.currency()
    );
    if (!data) return null;

    return {
      cards: [
        { labelKey: 'employees', value: this.number(data.count) },
        { labelKey: 'average', value: this.number(data.average) },
        { labelKey: 'minimum', value: this.number(data.minimum) },
        { labelKey: 'maximum', value: this.number(data.maximum) },
      ] satisfies Card[],
      ranges: data.ranges.map(({ from, to, count }) => ({
        label:
          to === null
            ? this.t('rangeFrom', { from: this.number(from) })
            : `${this.number(from)} – ${this.number(to)}`,
        count: this.number(count),
        share: this.share(count, data.count),
      })),
      departments: data.departments.map(row => ({
        name: row.name || this.t('notSpecified'),
        count: this.number(row.count),
        average: this.number(row.average),
        minimum: this.number(row.minimum),
        maximum: this.number(row.maximum),
      })),
    };
  });

  salaryColumns = computed<TableColumn[]>(() => [
    { key: 'name', label: this.t('department'), width: '36%' },
    ...['employees', 'average', 'minimum', 'maximum'].map(
      (label): TableColumn => ({
        key: label === 'employees' ? 'count' : label,
        label: this.t(label),
        width: '16%',
        align: 'right',
      })
    ),
  ]);

  recentHires = computed(() =>
    (this.statistics()?.recentHires ?? []).map(hire => ({
      ...hire,
      hireDate: this.localeService.formatDay(hire.hireDate),
    }))
  );

  hireColumns = computed<TableColumn[]>(() => {
    const label = (key: string) => {
      this.textsLoaded();
      return this.translationService.translate(`employees.columns.${key}`);
    };
    return [
      { key: 'fullName', label: label('name'), width: '28%' },
      { key: 'positionTitle', label: label('position'), width: '26%' },
      { key: 'departmentName', label: label('department'), width: '28%' },
      { key: 'hireDate', label: label('hireDate'), width: '18%' },
    ];
  });

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.error.set(null);
    this.employeeService
      .getStatistics()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: statistics => {
          this.statistics.set(statistics);
          this.currency.set(statistics.personal?.salaries[0]?.currency ?? '');
        },
        error: error => this.error.set(error.message || this.t('loadFailed')),
      });
  }

  openEmployee(hire: unknown): void {
    this.router.navigate(['/private/employees', (hire as { id: number }).id]);
  }

  private t(key: string, params?: Record<string, string | number>): string {
    this.textsLoaded();
    return this.translationService.translate(
      `employees.reports.${key}`,
      params
    );
  }

  private number(value: number, options?: Intl.NumberFormatOptions): string {
    this.textsLoaded();
    return this.localeService.formatNumber(value, options);
  }

  private share(count: number, total: number): string {
    return this.number(total ? count / total : 0, {
      style: 'percent',
      maximumFractionDigits: 1,
    });
  }
}
