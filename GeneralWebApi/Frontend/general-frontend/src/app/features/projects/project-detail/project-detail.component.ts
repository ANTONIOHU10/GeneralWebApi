// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/projects/project-detail/project-detail.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Observable, Subject, of, timer } from 'rxjs';
import {
  catchError,
  debounce,
  filter,
  switchMap,
  take,
  tap,
} from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDatepickerComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { FormOptionsService } from '../../../Shared/services/form-options.service';
import { DetailState } from '../../../Shared/utils/detail-state';
import { createRouteId } from '../../../Shared/utils/route-id';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { BreadcrumbService } from '@core/services/breadcrumb.service';
import { LocaleService } from '@core/services/locale.service';
import { ProjectService } from '@core/services/project.service';
import {
  ProjectAssignment,
  ProjectDetail,
} from 'app/contracts/projects/project.model';
import { getToday } from '../../contracts/contract-dates';
import {
  ChartData,
  StatisticsChartComponent,
} from '../../statistics/statistics-chart/statistics-chart.component';
import { ProjectFormComponent } from '../project-form/project-form.component';
import { STATUS_VARIANTS } from '../project-status';
import {
  AssignmentDraft,
  checkAssignment,
  getMonths,
  getStatus,
  toAssignment,
  toAssignmentDraft,
} from '../project-values';

/**
 * The budget of a project, the employees assigned to it and what they cost by month
 */
@Component({
  selector: 'app-project-detail',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDatepickerComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    ProjectFormComponent,
    StatisticsChartComponent,
  ],
  templateUrl: './project-detail.component.html',
  styleUrl: './project-detail.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectDetailComponent {
  private projectService = inject(ProjectService);
  private localeService = inject(LocaleService);
  private dialogService = inject(DialogService);
  private formOptions = inject(FormOptionsService);
  private breadcrumbService = inject(BreadcrumbService);
  private destroyRef = inject(DestroyRef);
  private router = inject(Router);
  protected t = createTranslator();

  // Same rule as the API: managers only assign employees
  readonly canEdit = inject(AuthService).getRolesFromToken().includes('Admin');
  readonly state = new DetailState<ProjectDetail>({
    id: createRouteId().id,
    find: id => this.projectService.getProject(id),
  });
  readonly saveState = new SaveState();
  readonly project = this.state.item;

  /** The employee in the form, null for a new one */
  editing = signal<ProjectAssignment | null>(null);
  draft = signal<AssignmentDraft | null>(null);
  /** Errors are shown after the first attempt to save */
  private submitted = signal(false);
  private problems = computed(() =>
    checkAssignment(this.draft()!, this.project()!)
  );
  errors = computed(() =>
    this.submitted()
      ? Object.fromEntries(
          Object.entries(this.problems()).map(([k, key]) => [k, this.t(key)])
        )
      : {}
  );
  personOptions = signal<SelectOption[]>([]);
  searching = signal(false);
  personSearch$ = new Subject<string>();

  status = computed(() => {
    const status = getStatus(this.project()!, getToday());
    return {
      text: this.t(`projects.status.${status}`),
      variant: STATUS_VARIANTS[status],
    };
  });

  tiles = computed(() => {
    const project = this.project()!;
    const { budget, costSoFar, expectedCost, monthsBegun } = project;
    const left = budget - expectedCost;
    return [
      { name: this.t('projects.budget'), value: budget, note: '', bad: false },
      {
        name: this.t('budgets.tiles.soFar'),
        value: costSoFar,
        note: monthsBegun
          ? this.t('budgets.until', {
              month: this.months()[monthsBegun - 1].name,
            })
          : this.t('projects.notBegun'),
        bad: false,
      },
      {
        name: this.t('projects.expected'),
        value: expectedCost,
        note: this.t('budgets.expectedNote'),
        bad: false,
      },
      {
        name: this.t('budgets.tiles.left'),
        value: left,
        note: this.t(left < 0 ? 'budgets.notEnough' : 'budgets.enough'),
        bad: left < 0,
      },
    ].map(tile => ({ ...tile, value: this.format(tile.value) }));
  });

  months = computed(() => {
    const project = this.project()!;
    return getMonths(project).map(row => {
      const getName = (month: 'short' | 'long', year?: 'numeric') =>
        new Date(row.year, row.month, 1).toLocaleDateString(
          this.localeService.getLocaleCode(),
          { month, year }
        );
      return {
        ...row,
        name: getName('long', 'numeric'),
        short: getName('short'),
        cells: [
          row.salaries,
          row.contributions,
          row.benefits,
          row.cost,
          row.soFar,
        ].map(value => this.format(value)),
        // From the month in which the budget is used up
        isOver: row.soFar > project.budget,
      };
    });
  });

  chart = computed<ChartData>(() => {
    const months = this.months();
    return {
      type: 'line',
      label: this.t('projects.byMonth'),
      buckets: months.map(({ name, short }) => ({ short, full: name })),
      series: [
        {
          name: this.t('projects.totalCost'),
          color: 'var(--chart-1)',
          values: months.map(({ soFar }) => soFar),
          total: null,
        },
        {
          name: this.t('projects.budget'),
          color: 'var(--text-tertiary)',
          dashed: true,
          values: months.map(() => this.project()!.budget),
          total: null,
        },
      ],
      whole: true,
      sumLabel: '',
      format: value => this.format(value),
      formatAxis: value => this.format(value),
    };
  });

  team = computed(() =>
    this.project()!.assignments.map(assignment => ({
      assignment,
      period: this.getPeriod(assignment),
      cost: this.format(assignment.expectedCost),
    }))
  );

  constructor() {
    this.destroyRef.onDestroy(() => this.breadcrumbService.pageName.set(''));
    effect(() => {
      this.breadcrumbService.pageName.set(this.project()?.name ?? '');
    });

    this.personSearch$
      .pipe(
        tap(() => this.searching.set(true)),
        debounce(term => timer(term ? 300 : 0)),
        switchMap(term =>
          this.formOptions
            .employees()(term.trim())
            .pipe(catchError(() => of([] as SelectOption[])))
        ),
        takeUntilDestroyed()
      )
      .subscribe(options => {
        // Keep the chosen one, so that the name can still be shown
        const chosen = this.personOptions().filter(
          ({ value }) =>
            value === this.draft()?.employeeId &&
            !options.some(option => option.value === value)
        );
        this.personOptions.set([...chosen, ...options]);
        this.searching.set(false);
      });
  }

  back(): void {
    this.router.navigate(['/private/projects']);
  }

  saved(): void {
    this.state.editing.set(false);
    this.state.load();
  }

  open(assignment?: ProjectAssignment): void {
    this.submitted.set(false);
    this.editing.set(assignment ?? null);
    this.draft.set(toAssignmentDraft(this.project()!, assignment));
    setTimeout(() =>
      document
        .getElementById('assignment-form')
        ?.scrollIntoView({ block: 'nearest' })
    );
  }

  close(): void {
    this.draft.set(null);
    this.editing.set(null);
  }

  change(values: Partial<AssignmentDraft>): void {
    this.draft.update(draft => draft && { ...draft, ...values });
  }

  submit(): void {
    this.submitted.set(true);
    if (Object.keys(this.problems()).length) return;
    const editing = this.editing();
    this.saveState.save(
      this.projectService.saveAssignment(
        editing?.id ?? null,
        toAssignment(this.draft()!, this.project()!.id, editing?.version)
      ),
      this.project()!.name,
      () => {
        this.close();
        this.state.load();
      }
    );
  }

  removeAssignment({ id, employeeName }: ProjectAssignment): void {
    this.remove(
      this.t('projects.removeMessage', { name: employeeName }),
      this.projectService.removeAssignment(id),
      employeeName,
      () => {
        this.close();
        this.state.load();
      }
    );
  }

  removeProject({ id, name }: ProjectDetail): void {
    this.remove(
      this.t('projects.deleteMessage', { name }),
      this.projectService.remove(id),
      name,
      () => this.back()
    );
  }

  private remove(
    message: string,
    request: Observable<unknown>,
    name: string,
    removed: () => void
  ): void {
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message,
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.saveState.save(request, name, removed));
  }

  protected getPeriod(item: { startDate: string; endDate: string }): string {
    return `${this.localeService.formatDay(item.startDate)} – ${this.localeService.formatDay(item.endDate)}`;
  }

  private format(value: number | null): string {
    if (value === null) return '–';
    return this.localeService.formatNumber(value, {
      style: 'currency',
      currency: this.project()!.currency,
      maximumFractionDigits: 0,
    });
  }
}
