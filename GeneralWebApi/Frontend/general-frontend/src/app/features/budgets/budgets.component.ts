// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/budgets/budgets.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, of } from 'rxjs';
import { catchError, startWith, switchMap } from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../Shared/components/base';
import { SaveState } from '../../Shared/utils/save-state';
import { createTranslator } from '../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { BudgetService } from '@core/services/budget.service';
import { LocaleService } from '@core/services/locale.service';
import { Budget, DepartmentCost } from 'app/contracts/budgets/budget.model';
import { getToday } from '../contracts/contract-dates';
import {
  ChartData,
  StatisticsChartComponent,
} from '../statistics/statistics-chart/statistics-chart.component';
import {
  BudgetDraft,
  DepartmentDraft,
  MONTHS,
  checkDraft,
  combine,
  getCosts,
  propose,
  sum,
  summarize,
  toDraft,
  toSave,
  typeMonth,
  typeYear,
} from './budget-values';

const ROWS = 50;

/**
 * What the departments may cost in a year, and what they do. Admins change it
 */
@Component({
  selector: 'app-budgets',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    StatisticsChartComponent,
  ],
  templateUrl: './budgets.component.html',
  styleUrl: './budgets.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BudgetsComponent {
  private budgetService = inject(BudgetService);
  private localeService = inject(LocaleService);
  protected t = createTranslator();
  private load$ = new Subject<void>();

  readonly state = new SaveState();
  // Same rule as the API
  readonly canEdit = inject(AuthService).getRolesFromToken().includes('Admin');
  private readonly thisYear = Number(getToday().slice(0, 4));
  readonly yearOptions: SelectOption[] = [1, 0, -1, -2].map(offset => ({
    value: this.thisYear + offset,
    label: String(this.thisYear + offset),
  }));

  year = signal(this.thisYear);
  budget = signal<Budget | null>(null);
  error = signal<string | null>(null);
  search = signal('');
  private limit = signal(ROWS);
  /** The department shown by month, null for all of them */
  private selectedId = signal<number | null>(null);

  /** null while nothing is changed */
  draft = signal<BudgetDraft | null>(null);
  /** The department whose months are typed one by one */
  openId = signal<number | null>(null);
  check = computed(() => {
    const draft = this.draft();
    return draft && checkDraft(draft);
  });

  private all = computed(() => combine(this.budget()?.departments ?? []));
  monthNames = computed(() =>
    MONTHS.map(month => {
      const name = (format: 'short' | 'long') =>
        new Date(this.year(), month, 1).toLocaleDateString(
          this.localeService.getLocaleCode(),
          { month: format }
        );
      return { short: name('short'), full: `${name('long')} ${this.year()}` };
    })
  );

  tiles = computed(() => {
    const budget = this.budget();
    if (!budget) return [];
    const { soFar, expected, left } = summarize(
      getCosts(this.all()),
      budget.total ?? 0,
      budget.monthsBegun
    );
    const allocated = sum(this.all().budget);
    const total = budget.total;
    const tile = (
      id: string,
      value: number | null,
      note = '',
      bad = false
    ) => ({
      name: this.t(`budgets.tiles.${id}`),
      value: this.format(value),
      note,
      bad,
    });
    return [
      tile(
        'total',
        total,
        total === null
          ? this.t('budgets.none')
          : this.t('budgets.unallocated', {
              amount: this.format(total - allocated),
            })
      ),
      tile('soFar', soFar, this.getMonthsNote(budget.monthsBegun)),
      tile('expected', expected, this.t('budgets.expectedNote')),
      tile(
        'left',
        total === null ? null : left,
        total === null
          ? ''
          : this.t(left < 0 ? 'budgets.notEnough' : 'budgets.enough'),
        total !== null && left < 0
      ),
    ];
  });

  private matching = computed(() => {
    const budget = this.budget();
    if (!budget) return [];
    const term = this.search().trim().toLocaleLowerCase();
    const editing = !!this.draft();
    return budget.departments.filter(
      department =>
        department.name.toLocaleLowerCase().includes(term) &&
        // Nothing to see for those without employees, but they can get a budget
        (editing
          ? department.departmentId !== null
          : sum([...department.budget, ...getCosts(department)]) > 0)
    );
  });
  hiddenCount = computed(() =>
    Math.max(this.matching().length - this.limit(), 0)
  );
  rows = computed(() =>
    this.matching()
      .slice(0, this.limit())
      .map(department => {
        const summary = summarize(
          getCosts(department),
          sum(department.budget),
          this.budget()!.monthsBegun
        );
        const { departmentId, isDeleted } = department;
        const name = this.getName(department);
        return {
          id: departmentId,
          name: isDeleted ? this.t('budgets.deleted', { name }) : name,
          budget: summary.budget ? this.format(summary.budget) : '–',
          soFar: this.format(summary.soFar),
          expected: this.format(summary.expected),
          left: summary.budget ? this.format(summary.left) : '–',
          isOver: summary.budget > 0 && summary.left < 0,
        };
      })
  );

  /** One department or all of them, by month */
  selected = computed(() => {
    const department = this.budget()?.departments.find(
      d => d.departmentId !== null && d.departmentId === this.selectedId()
    );
    return department
      ? { name: department.name, isAll: false, cost: department }
      : { name: this.t('budgets.all'), isAll: true, cost: this.all() };
  });
  months = computed(() => {
    const { cost } = this.selected();
    const costs = getCosts(cost);
    const begun = this.budget()?.monthsBegun ?? 0;
    const getRow = (name: string, values: number[], isExpected: boolean) => ({
      name,
      isExpected,
      cells: values.map(value => this.format(value)),
      isOver: values[0] > 0 && values[5] < 0,
    });
    const rows = MONTHS.map(i =>
      getRow(
        this.monthNames()[i].full,
        [
          cost.budget[i],
          cost.salaries[i],
          cost.contributions[i],
          cost.benefits[i],
          costs[i],
          cost.budget[i] - costs[i],
        ],
        i >= begun
      )
    );
    const lists = [cost.budget, cost.salaries, cost.contributions];
    const totals = [...lists, cost.benefits, costs].map(sum);
    const total = getRow(
      this.t('budgets.year'),
      [...totals, totals[0] - totals[4]],
      false
    );
    return { rows, total };
  });
  chart = computed<ChartData>(() => {
    const { name, cost } = this.selected();
    const values = getCosts(cost);
    return {
      type: 'line',
      label: `${this.t('budgets.byMonth')}: ${name}`,
      buckets: this.monthNames(),
      series: [
        {
          name: this.t('budgets.cost'),
          color: 'var(--chart-1)',
          values,
          total: sum(values),
        },
        {
          name: this.t('budgets.tiles.allocated'),
          color: 'var(--text-tertiary)',
          dashed: true,
          values: cost.budget,
          total: null,
        },
      ],
      whole: true,
      sumLabel: '',
      format: value => this.format(value),
      formatAxis: value => this.format(value),
    };
  });

  constructor() {
    this.load$
      .pipe(
        startWith(undefined),
        switchMap(() =>
          this.budgetService.getBudget(this.year()).pipe(
            catchError((error: Error) => {
              this.error.set(error.message);
              return of(null);
            })
          )
        ),
        takeUntilDestroyed()
      )
      .subscribe(budget => this.budget.set(budget));
  }

  load(): void {
    this.error.set(null);
    this.load$.next();
  }

  changeYear(year: number): void {
    this.year.set(year);
    this.budget.set(null);
    this.load();
  }

  changeSearch(search: string): void {
    this.search.set(search);
    this.limit.set(ROWS);
  }

  showMore(): void {
    this.limit.update(limit => limit + ROWS);
  }

  select(id: number | null): void {
    this.selectedId.set(id);
  }

  edit(): void {
    this.openId.set(null);
    this.draft.set(toDraft(this.budget()!));
  }

  cancel(): void {
    this.draft.set(null);
  }

  fillIn(): void {
    this.draft.update(draft => draft && propose(this.budget()!, draft));
  }

  setTotal(total: unknown): void {
    this.draft.update(
      draft => draft && { ...draft, total: String(total ?? '') }
    );
  }

  setYear(id: number, text: string): void {
    this.setDepartment(id, typeYear(text));
  }

  setMonth(id: number, month: number, text: string): void {
    const old = this.draft()!.departments[id];
    this.setDepartment(id, typeMonth(old, month, text));
  }

  toggleMonths(id: number): void {
    this.openId.update(open => (open === id ? null : id));
  }

  submit(): void {
    const draft = this.draft();
    if (!draft || !this.check()?.valid) return;
    this.state.save(
      this.budgetService.save(
        this.year(),
        toSave(draft, this.budget()!.version)
      ),
      `${this.t('budgets.title')} ${this.year()}`,
      () => {
        this.draft.set(null);
        this.load();
      }
    );
  }

  protected format(value: number | null): string {
    if (value === null) return '–';
    return this.localeService.formatNumber(value, {
      style: 'currency',
      currency: this.budget()?.currency || 'EUR',
      maximumFractionDigits: 0,
    });
  }

  private setDepartment(id: number, department: DepartmentDraft): void {
    this.draft.update(
      draft =>
        draft && {
          ...draft,
          departments: { ...draft.departments, [id]: department },
        }
    );
  }

  private getName({ departmentId, name }: DepartmentCost): string {
    return departmentId === null ? this.t('budgets.noDepartment') : name;
  }

  private getMonthsNote(begun: number): string {
    return begun
      ? this.t('budgets.until', { month: this.monthNames()[begun - 1].full })
      : this.t('budgets.notBegun');
  }
}
