// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/projects/project-list/project-list.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Subject, of } from 'rxjs';
import { catchError, startWith, switchMap } from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  PaginationConfig,
  SearchConfig,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { PagedResult } from 'app/contracts/contracts/contract.model';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { ProjectService } from '@core/services/project.service';
import { Project } from 'app/contracts/projects/project.model';
import { getToday } from '../../contracts/contract-dates';
import { ProjectFormComponent } from '../project-form/project-form.component';
import { STATUS_VARIANTS } from '../project-status';
import { getStatus } from '../project-values';

/**
 * Projects with their budget and what they cost. Admins add new ones
 */
@Component({
  selector: 'app-project-list',
  standalone: true,
  imports: [
    RouterLink,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    ProjectFormComponent,
  ],
  templateUrl: './project-list.component.html',
  styleUrl: './project-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectListComponent {
  private projectService = inject(ProjectService);
  private localeService = inject(LocaleService);
  private router = inject(Router);
  protected t = createTranslator();
  private load$ = new Subject<void>();

  // Same rule as the API
  readonly canEdit = inject(AuthService).getRolesFromToken().includes('Admin');

  searchTerm = signal('');
  page = signal(1);
  pageSize = signal(10);
  result = signal<PagedResult<Project> | null>(null);
  error = signal<string | null>(null);
  adding = signal(false);

  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };
  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.t('projects.search'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));

  rows = computed(() =>
    this.result()?.items.map(project => {
      const status = getStatus(project, getToday());
      const left = project.budget - project.expectedCost;
      const format = (value: number) =>
        this.localeService.formatNumber(value, {
          style: 'currency',
          currency: project.currency,
          maximumFractionDigits: 0,
        });
      return {
        id: project.id,
        name: project.name,
        period: `${this.localeService.formatDay(project.startDate)} – ${this.localeService.formatDay(project.endDate)}`,
        status: this.t(`projects.status.${status}`),
        variant: STATUS_VARIANTS[status],
        employees: project.employeeCount,
        amounts: [
          project.budget,
          project.costSoFar,
          project.expectedCost,
          left,
        ].map(format),
        isOver: left < 0,
      };
    })
  );

  constructor() {
    this.load$
      .pipe(
        startWith(undefined),
        switchMap(() =>
          this.projectService
            .search({
              searchTerm: this.searchTerm().trim() || undefined,
              pageNumber: this.page(),
              pageSize: this.pageSize(),
            })
            .pipe(
              catchError((error: Error) => {
                this.error.set(error.message);
                return of(null);
              })
            )
        ),
        takeUntilDestroyed()
      )
      .subscribe(result => this.result.set(result));
  }

  load(): void {
    this.error.set(null);
    this.load$.next();
  }

  changeSearch(term: string): void {
    this.searchTerm.set(term ?? '');
    this.changePage(1);
  }

  changePage(page: number): void {
    this.page.set(page);
    this.load();
  }

  changePageSize(size: number): void {
    this.pageSize.set(size);
    this.changePage(1);
  }

  /** The next step is to assign employees */
  open(id: number): void {
    this.router.navigate(['/private/projects', id]);
  }
}
