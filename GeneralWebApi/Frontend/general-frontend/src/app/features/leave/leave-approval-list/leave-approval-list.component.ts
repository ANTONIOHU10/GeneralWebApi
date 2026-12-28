// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-approval-list/leave-approval-list.component.ts
import {
  Component,
  DestroyRef,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { BehaviorSubject, Observable, Subscription } from 'rxjs';
import { filter } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
  BaseAvatarComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BasePromptDialogComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  BaseTableComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { getInitials } from '../../../Shared/utils/initials';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LeaveService } from '@core/services/leave.service';
import { LocaleService } from '@core/services/locale.service';
import { LeaveListQuery, LeaveRequest } from 'app/contracts/leave/leave.model';
import { formatPeriod } from '../leave-period';

type LeaveScope = 'pending' | 'upcoming';

/**
 * Leave requests that wait for a decision of the current user, and those already approved
 */
@Component({
  selector: 'app-leave-approval-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseAsyncStateComponent,
    BaseAvatarComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BasePromptDialogComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './leave-approval-list.component.html',
  styleUrls: ['./leave-approval-list.component.scss'],
})
export class LeaveApprovalListComponent implements OnInit {
  private leaveService = inject(LeaveService);
  private localeService = inject(LocaleService);
  private dialogService = inject(DialogService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();
  private loading?: Subscription;

  readonly state = new SaveState();

  /** Requests to decide on, or approved leave that can still be cancelled */
  scope = signal<LeaveScope>('pending');
  readonly getInitials = getInitials;

  requests$ = new BehaviorSubject<LeaveRequest[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Search, sorting and pagination, done by the API. Without a column, the
  // leave that starts first comes first
  searchTerm = signal('');
  sortColumn = signal('');
  sortDirection = signal<'asc' | 'desc'>('asc');
  totalItems = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.pageSize()))
  );

  /** Request whose rejection is being explained in the dialog */
  rejected = signal<LeaveRequest | null>(null);

  scopeOptions = computed<SelectOption[]>(() => [
    { value: 'pending', label: this.t('leave.approvals.pending') },
    { value: 'upcoming', label: this.t('leave.approvals.upcoming') },
  ]);

  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.t('approvals.searchPlaceholder'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'employeeName',
      label: this.t('approvals.columns.employee'),
      width: '21%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
      sortable: true,
    },
    {
      key: 'type',
      label: this.t('common.type'),
      width: '19%',
      type: 'custom',
      templateKey: 'type',
      sortable: true,
    },
    {
      key: 'startDate',
      label: this.t('leave.columns.period'),
      width: '25%',
      type: 'custom',
      templateKey: 'date',
      sortable: true,
    },
    {
      key: 'workingDays',
      label: this.t('leave.columns.workingDays'),
      width: '16%',
      type: 'number',
      sortable: true,
    },
    {
      key: 'actions',
      label: '',
      width: '19%',
      align: 'right',
      type: 'custom',
      templateKey: 'actions',
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false, // The buttons are in a column
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  rejectDialogConfig = computed(() => ({
    title: this.t('leave.approvals.rejectTitle'),
    message: this.t('approvals.dialog.rejectMessage'),
    label: this.t('leave.form.reason'),
    placeholder: this.t('approvals.dialog.rejectPlaceholder'),
    confirmText: this.t('approvals.actions.reject'),
    cancelText: this.t('common.cancel'),
    confirmVariant: 'danger' as const,
    icon: 'close',
    required: true,
    maxLength: 500,
    rows: 4,
  }));

  ngOnInit(): void {
    this.load();
  }

  formatPeriod(request: LeaveRequest): string {
    return formatPeriod(request, this.localeService, this.t);
  }

  formatDays(days: number): string {
    return this.localeService.formatNumber(days);
  }

  setScope(scope: LeaveScope): void {
    this.scope.set(scope);
    this.requests$.next([]); // Their buttons would be those of the other choice
    this.loadFirstPage();
  }

  onSearch(term: string): void {
    this.searchTerm.set(term ?? '');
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

  onApprove(request: LeaveRequest): void {
    this.dialogService
      .confirm({
        title: this.t('leave.approvals.approveTitle'),
        message: this.t('leave.approvals.approveMessage', {
          name: request.employeeName,
          period: this.formatPeriod(request),
        }),
        confirmText: this.t('approvals.actions.approve'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
        icon: 'check',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.decide(this.leaveService.approve(request.id), request)
      );
  }

  onCancel(request: LeaveRequest): void {
    this.dialogService
      .confirm({
        title: this.t('leave.approvals.cancelTitle'),
        message: this.t('leave.approvals.cancelMessage', {
          name: request.employeeName,
          period: this.formatPeriod(request),
        }),
        confirmText: this.t('leave.approvals.cancelTitle'),
        cancelText: this.t('leave.approvals.keep'),
        confirmVariant: 'danger',
        icon: 'undo',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.decide(this.leaveService.cancel(request.id), request)
      );
  }

  onReject(reason: string): void {
    const request = this.rejected();
    this.rejected.set(null);
    if (request && reason?.trim()) {
      this.decide(this.leaveService.reject(request.id, reason.trim()), request);
    }
  }

  onRetryLoad = () => this.load();

  private decide(
    action: Observable<LeaveRequest>,
    request: LeaveRequest
  ): void {
    this.state.save(action, request.employeeName, ({ id }) => {
      const others = this.requests$.value.filter(other => other.id !== id);
      this.requests$.next(others);
      // Other requests of the employee have fewer or more days left, and the
      // first one of the next page moves up
      this.load(!others.length);
    });
  }

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.load();
  }

  private load(showLoading = true): void {
    this.loading$.next(showLoading);
    this.error$.next(null);
    this.loading?.unsubscribe(); // An answer for the other choice would be wrong
    const query: LeaveListQuery = {
      searchTerm: this.searchTerm().trim() || undefined,
      sortBy: this.sortColumn() || undefined,
      sortDescending: this.sortDirection() === 'desc',
      pageNumber: this.currentPage(),
      pageSize: this.pageSize(),
    };
    const requests$ =
      this.scope() === 'pending'
        ? this.leaveService.getPending(query)
        : this.leaveService.getUpcoming(query);
    this.loading = requests$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          if (!items.length && this.currentPage() > this.totalPages()) {
            this.onPageChange(this.totalPages()); // The last page is empty now
            return;
          }
          this.requests$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load leave');
          this.loading$.next(false);
        },
      });
  }
}
