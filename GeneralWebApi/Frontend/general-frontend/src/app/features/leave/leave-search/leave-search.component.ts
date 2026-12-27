// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-search/leave-search.component.ts
import {
  Component,
  DestroyRef,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { BehaviorSubject, Subscription } from 'rxjs';
import {
  BadgeVariant,
  BaseAsyncStateComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseDatepickerComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  BaseTableComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { getInitials } from '../../../Shared/utils/initials';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LeaveService } from '@core/services/leave.service';
import { LocaleService } from '@core/services/locale.service';
import {
  LEAVE_STATUSES,
  LEAVE_TYPES,
  LeaveSearch,
  LeaveSearchRow,
  LeaveStatus,
} from 'app/contracts/leave/leave.model';
import { getToday } from '../../contracts/contract-dates';
import { formatPeriod } from '../leave-period';
import { STATUS_VARIANTS } from '../leave-status';

/**
 * Leave of the direct reports, or of everybody for an admin
 */
@Component({
  selector: 'app-leave-search',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseAsyncStateComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseDatepickerComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './leave-search.component.html',
  styleUrls: ['./leave-search.component.scss'],
})
export class LeaveSearchComponent {
  private leaveService = inject(LeaveService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private loadRequest?: Subscription;
  private t = createTranslator();

  readonly getInitials = getInitials;

  rows$ = new BehaviorSubject<LeaveSearchRow[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Filters
  searchTerm = signal('');
  type = signal('');
  status = signal('');
  period = signal(''); // 'month', 'year', 'custom', or empty for all
  from = signal('');
  to = signal('');

  // Sorting and pagination, done by the API
  sortColumn = signal('startDate');
  sortDirection = signal<'asc' | 'desc'>('desc');
  totalItems = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.pageSize()))
  );
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.t('approvals.searchPlaceholder'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));
  typeOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('leave.allTypes') },
    ...LEAVE_TYPES.map(value => ({
      value,
      label: this.t(`leave.types.${value}`),
    })),
  ]);
  statusOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('leave.anyStatus') },
    ...LEAVE_STATUSES.map(value => ({
      value,
      label: this.t(`leave.statuses.${value}`),
    })),
  ]);
  periodOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('auditLogs.anyTime') },
    { value: 'month', label: this.t('leave.search.month') },
    { value: 'year', label: this.t('leave.search.year') },
    { value: 'custom', label: this.t('auditLogs.customPeriod') },
  ]);

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'employeeName',
      label: this.t('approvals.columns.employee'),
      width: '27%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
      sortable: true,
    },
    {
      key: 'type',
      label: this.t('common.type'),
      width: '15%',
      type: 'custom',
      templateKey: 'type',
      sortable: true,
    },
    {
      key: 'startDate',
      label: this.t('leave.columns.period'),
      width: '27%',
      type: 'custom',
      templateKey: 'date',
      sortable: true,
    },
    {
      key: 'workingDays',
      label: this.t('leave.columns.workingDays'),
      width: '17%',
      type: 'number',
      sortable: true,
    },
    {
      key: 'status',
      label: this.t('common.status'),
      width: '14%',
      type: 'custom',
      templateKey: 'status',
      sortable: true,
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false, // Decisions are made on the approvals page
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };

  constructor() {
    this.load();
  }

  filterBy(filter: WritableSignal<string>, value: string): void {
    filter.set(value ?? '');
    this.loadFirstPage();
  }

  onSort({
    column,
    direction,
  }: {
    column: string;
    direction: 'asc' | 'desc';
  }): void {
    this.sortColumn.set(column);
    this.sortDirection.set(direction);
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.load();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  formatPeriod(row: LeaveSearchRow): string {
    return formatPeriod(row, this.localeService, this.t);
  }

  getStatusVariant(status: LeaveStatus): BadgeVariant {
    return STATUS_VARIANTS[status];
  }

  onRetryLoad = () => this.load();

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.load();
  }

  private load(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.leaveService
      .search({
        searchTerm: this.searchTerm().trim() || undefined,
        type: this.type() || undefined,
        status: this.status() || undefined,
        ...this.getPeriod(),
        sortBy: this.sortColumn(),
        sortDescending: this.sortDirection() === 'desc',
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          this.rows$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load leave');
          this.loading$.next(false);
        },
      });
  }

  /** Days without a time, first and last one included */
  private getPeriod(): Pick<LeaveSearch, 'from' | 'to'> {
    const [year, month] = getToday().split('-').map(Number);
    switch (this.period()) {
      case 'month': {
        const start = getToday().slice(0, 8);
        const lastDay = new Date(year, month, 0).getDate();
        return { from: `${start}01`, to: `${start}${lastDay}` };
      }
      case 'year':
        return { from: `${year}-01-01`, to: `${year}-12-31` };
      case 'custom':
        return { from: this.from() || undefined, to: this.to() || undefined };
      default:
        return {};
    }
  }
}
