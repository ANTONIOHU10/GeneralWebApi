// src/app/features/employees/employee-list/employee-list.component.ts
import { Component, signal, inject, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, from, of, Observable } from 'rxjs';
import {
  takeUntil,
  filter,
  take,
  switchMap,
  concatMap,
  delay,
  map,
  distinctUntilChanged,
  debounceTime,
  catchError,
} from 'rxjs/operators';
import { AddEmployeeComponent } from '../add-employee/add-employee.component';
import { EmployeeCardComponent } from '../employee-card/employee-card.component';
import { EmployeeReportsComponent } from '../employee-reports/employee-reports.component';
import { EmployeeSettingsComponent } from '../employee-settings/employee-settings.component';
import { SearchEmployeeComponent } from '../search-employee/search-employee.component';
import { EmployeeDetailComponent } from '../employee-detail/employee-detail.component';
import { EmployeeHierarchyComponent } from '../employee-hierarchy/employee-hierarchy.component';
import {
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseModalComponent,
  BaseSelectComponent,
  BaseDropdownComponent,
  BasePaginationComponent,
  BaseViewSwitchComponent,
  DropdownItem,
  PaginationConfig,
  SelectOption,
  TableColumn,
  TableAction,
  TableConfig,
  SearchConfig,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { DepartmentService } from '@core/services/department.service';
import { PositionService } from '@core/services/position.service';
import { EmployeeFacade } from '@store/employee/employee.facade';
import { Employee } from 'app/contracts/employees/employee.model';
import {
  DialogService,
  NotificationService,
  LoadingService,
  OperationNotificationService,
} from '../../../Shared/services';
import { getStatusLabelKey, getStatusVariant } from '../employee-status';

@Component({
  selector: 'app-employee-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AddEmployeeComponent,
    EmployeeCardComponent,
    EmployeeReportsComponent,
    EmployeeSettingsComponent,
    SearchEmployeeComponent,
    EmployeeDetailComponent,
    EmployeeHierarchyComponent,
    BaseModalComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseSelectComponent,
    BaseDropdownComponent,
    BasePaginationComponent,
    BaseViewSwitchComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-list.component.html',
  styleUrls: ['./employee-list.component.scss'],
})
export class EmployeeListComponent implements OnInit, OnDestroy {
  private employeeFacade = inject(EmployeeFacade);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private loadingService = inject(LoadingService);
  private operationNotification = inject(OperationNotificationService);
  private translationService = inject(TranslationService);
  private departmentService = inject(DepartmentService);
  private positionService = inject(PositionService);
  private destroy$ = new Subject<void>();

  // Observable streams from NgRx store
  employees$ = this.employeeFacade.employees$;
  loading$ = this.employeeFacade.loading$;
  error$ = this.employeeFacade.error$;
  pagination$ = this.employeeFacade.pagination$;
  filters$ = this.employeeFacade.filters$;
  private filters = toSignal(this.filters$, { requireSync: true });
  operationInProgress$ = this.employeeFacade.operationInProgress$;
  // Local state
  activeTab = signal<'list' | 'add' | 'reports' | 'settings' | 'byDepartment'>(
    'list'
  );
  selectedEmployeeForDetail: Employee | null = null;
  isDetailModalOpen = false;
  detailMode: 'edit' | 'view' = 'view'; // Default to view mode

  totalItems$: Observable<number> = this.pagination$.pipe(
    map(pagination => pagination.totalItems)
  );
  currentPage$: Observable<number> = this.pagination$.pipe(
    map(pagination => pagination.currentPage)
  );

  // Filter options. Departments and positions are searched on the server,
  // which returns at most 100 of them at a time.
  departmentOptions = signal<SelectOption[]>([]);
  positionOptions = signal<SelectOption[]>([]);
  statusOptions: SelectOption[] = [];

  readonly getStatusVariant = getStatusVariant;
  readonly getStatusLabelKey = getStatusLabelKey;
  departmentSearch$ = new Subject<string>();
  positionSearch$ = new Subject<string>();

  // Current sort, as shown in the table header
  sortColumn = signal('fullName');
  sortDirection = signal<'asc' | 'desc'>('asc');

  searchConfig: SearchConfig = {};
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  // View mode: 'table' or 'card'
  viewMode = signal<'table' | 'card'>('table');

  // Hierarchy modal state
  showHierarchyModal = signal(false);
  selectedEmployeeForHierarchy = signal<Employee | null>(null);

  // Table configuration
  tableColumns: TableColumn[] = [];
  tableActions: TableAction[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination, shared with the cards
    showPagination: false,
    showSearch: false, // The filter bar has the search
    showActions: true,
    striped: true,
    hoverable: true,
    bordered: false,
    size: 'medium',
    loading: false,
    emptyMessage: 'No employees found',
    serverSidePagination: true,
    actionsMenu: true,
  };

  // Employees with the fullName field used by the table
  employeesArray$ = this.employees$.pipe(
    map(employees =>
      employees.map(e => ({ ...e, fullName: `${e.firstName} ${e.lastName}` }))
    )
  );

  // Less used pages of this feature, behind the "more" button
  moreItems: DropdownItem[] = [];

  ngOnInit() {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.initializeTexts();
        this.initializeTable();
      });

    this.setupOptions();
    this.employeeFacade.clearFilters(); // Also loads the first page
    this.setupOperationListeners();
  }

  /**
   * Initialize the menus and filters with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);

    this.moreItems = [
      {
        label: t('employees.advancedSearch'),
        icon: 'manage_search',
        onClick: () => this.onTabChange('byDepartment'),
      },
      {
        label: t('employees.tabs.settings'),
        icon: 'settings',
        onClick: () => this.onTabChange('settings'),
      },
    ];

    this.searchConfig = {
      placeholder: t('employees.filters.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };

    this.statusOptions = [
      { value: '', label: t('employees.filters.anyStatus') },
      ...['Active', 'Inactive', 'OnLeave', 'Terminated'].map(value => ({
        value,
        label: t(this.getStatusLabelKey(value)),
      })),
    ];
  }

  /**
   * Load the department and position options for the text typed in the filter
   */
  private setupOptions(): void {
    const load = (
      search$: Observable<string>,
      find: (searchTerm: string) => Observable<SelectOption[]>,
      allKey: string,
      options: typeof this.departmentOptions,
      selectedId: () => number | null
    ) =>
      search$
        .pipe(
          debounceTime(200),
          switchMap(searchTerm =>
            find(searchTerm).pipe(catchError(() => of([] as SelectOption[])))
          ),
          takeUntil(this.destroy$)
        )
        .subscribe(found => {
          // Keep the selected option, so that its name can still be shown
          const selected = options().filter(
            ({ value }) =>
              value !== null &&
              value === selectedId() &&
              !found.some(option => option.value === value)
          );
          options.set([
            { value: null, label: this.translationService.translate(allKey) },
            ...selected,
            ...found,
          ]);
        });

    load(
      this.departmentSearch$,
      searchTerm =>
        this.departmentService
          .getDepartments({ searchTerm, pageNumber: 1, pageSize: 100 })
          .pipe(
            map(({ data }) =>
              (data ?? []).map(d => ({ value: Number(d.id), label: d.name }))
            )
          ),
      'employees.filters.allDepartments',
      this.departmentOptions,
      () => this.filters().departmentId
    );
    load(
      this.positionSearch$,
      searchTerm =>
        this.positionService
          .getPositions({ searchTerm, pageNumber: 1, pageSize: 100 })
          .pipe(
            map(({ data }) =>
              (data ?? []).map(p => ({ value: Number(p.id), label: p.title }))
            )
          ),
      'employees.filters.allPositions',
      this.positionOptions,
      () => this.filters().positionId
    );
  }

  // Removed ngAfterViewInit - templates are now accessed via ContentChild in base-table component

  /**
   * Initialize table columns and actions
   */
  private initializeTable(): void {
    // Configure table columns with templateKey for ContentChild lookup
    this.tableColumns = [
      {
        key: 'fullName',
        label: this.translationService.translate('employees.columns.name'),
        width: '34%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true, // Will be mapped to 'firstname' in onTableSortChange
      },
      {
        key: 'position',
        label: this.translationService.translate('employees.columns.position'),
        width: '20%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'department',
        label: this.translationService.translate(
          'employees.columns.department'
        ),
        width: '20%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'status',
        label: this.translationService.translate('employees.columns.status'),
        width: '12%',
        type: 'custom',
        templateKey: 'status', // Matches ContentChild reference name
        sortable: true, // Will be mapped to 'employmentsstatus' in onTableSortChange
      },
      {
        key: 'phone',
        label: this.translationService.translate('employees.columns.phone'),
        width: '14%',
        type: 'text',
        sortable: false,
      },
    ];

    // Configure table actions
    this.tableActions = [
      {
        label: this.translationService.translate('table.actions.view'),
        icon: 'visibility',
        variant: 'primary',
        showLabel: false,
        onClick: (employee: unknown) => {
          this.onViewEmployee(employee as Employee);
        },
      },
      {
        label: this.translationService.translate(
          'employees.hierarchy.viewHierarchy'
        ),
        icon: 'people',
        variant: 'primary',
        showLabel: false,
        onClick: (employee: unknown) => {
          this.onViewHierarchy(employee as Employee);
        },
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'warning',
        showLabel: false,
        onClick: (employee: unknown) => {
          this.onEditEmployee(employee as Employee);
        },
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: (employee: unknown) => {
          this.onDeleteEmployee(employee as Employee);
        },
      },
    ];
  }

  /**
   * Get full name for employee
   */
  getFullName(employee: Employee): string {
    return `${employee.firstName} ${employee.lastName}`;
  }

  /**
   * Get initials for employee
   */
  getInitials(employee: Employee): string {
    return `${employee.firstName.charAt(0)}${employee.lastName.charAt(0)}`.toUpperCase();
  }

  /**
   * Translation key of the page title
   */
  viewTitle(): string {
    switch (this.activeTab()) {
      case 'add':
        return 'employees.tabs.add';
      case 'byDepartment':
        return 'employees.advancedSearch';
      case 'reports':
        return 'employees.tabs.reports';
      case 'settings':
        return 'employees.tabs.settings';
      default:
        return 'employees.title';
    }
  }

  /**
   * Setup listeners for employee operations to show notifications
   * Uses OperationNotificationService for unified operation monitoring
   *
   * All operations now go through NgRx Store, so autoShowLoading is enabled
   * to automatically show/hide loading indicators based on Store state.
   */
  private setupOperationListeners(): void {
    this.operationNotification.setup({
      error$: this.employeeFacade.error$,
      operationInProgress$: this.employeeFacade.operationInProgress$,
      destroy$: this.destroy$,
      autoShowLoading: true, // NgRx manages loading state through Store
    });
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  // set the pagination state to the current page
  loadEmployees(page: number) {
    this.employeeFacade.loadEmployees({ pageNumber: page });
  }

  /**
   * Handle edit employee action
   * Opens employee detail modal in edit mode
   */
  onEditEmployee(employee: Employee) {
    this.employeeFacade.selectEmployee(employee);
    this.selectedEmployeeForDetail = employee;
    this.detailMode = 'edit';
    this.isDetailModalOpen = true;
  }

  /**
   * Handle delete employee action with confirmation
   * Uses NgRx architecture: Dialog → Facade → Effect → Store → Notification
   */
  onDeleteEmployee(employee: Employee) {
    const employeeName = `${employee.firstName} ${employee.lastName}`;

    // Show confirmation dialog first
    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: this.translationService.translate('common.deleteConfirm.title'),
      message: this.translationService.translate(
        'employees.delete.confirmMessage',
        { name: employeeName }
      ),
      confirmText: this.translationService.translate('common.delete'),
      cancelText: this.translationService.translate('common.cancel'),
      confirmVariant: 'danger',
      icon: 'warning',
    });

    confirm$
      .pipe(
        take(1),
        takeUntil(this.destroy$),
        filter((confirmed: boolean) => confirmed)
      )
      .subscribe(() => {
        // Track operation for success notification
        this.operationNotification.trackOperation({
          type: 'delete',
          employeeName,
        });

        // Dispatch action through Facade (NgRx architecture)
        // Effect will handle HTTP call, Reducer will update Store,
        // OperationNotificationService will show notifications
        this.employeeFacade.deleteEmployee(employee.id);
      });
  }

  /**
   * Handle view employee action
   * Opens employee detail modal in view mode (read-only)
   */
  onViewEmployee(employee: Employee) {
    this.employeeFacade.selectEmployee(employee);
    this.selectedEmployeeForDetail = employee;
    this.detailMode = 'view';
    this.isDetailModalOpen = true;
  }

  /**
   * Handle close employee detail modal
   */
  onCloseDetailModal() {
    this.isDetailModalOpen = false;
    this.selectedEmployeeForDetail = null;
    this.detailMode = 'view'; // Reset to default
  }

  /**
   * Handle employee updated event
   * Reload employees to reflect changes
   */
  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  onEmployeeUpdated(employee: Employee) {
    // Reload employees to get updated data
    this.currentPage$.pipe(take(1)).subscribe(page => {
      this.loadEmployees(page);
    });
  }

  /**
   * Handle bulk delete action with confirmation
   * Uses Observable pattern for dialog confirmation
   */
  onBulkDelete(selectedEmployees: Employee[]) {
    if (selectedEmployees.length === 0) {
      this.notificationService.warning(
        'No Selection',
        'Please select employees to delete.'
      );
      return;
    }

    const employeeNames = selectedEmployees
      .map(e => `${e.firstName} ${e.lastName}`)
      .join(', ');

    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: this.translationService.translate('common.deleteConfirm.title'),
      message: this.translationService.translate(
        'employees.delete.bulkConfirmMessage',
        {
          count: selectedEmployees.length,
          names: employeeNames,
        }
      ),
      confirmText: this.translationService.translate(
        'employees.delete.deleteAll'
      ),
      cancelText: this.translationService.translate('common.cancel'),
      confirmVariant: 'danger',
      icon: 'warning',
    });

    confirm$
      .pipe(
        take(1),
        takeUntil(this.destroy$),
        filter((confirmed: boolean) => confirmed),
        switchMap(() => {
          // Track operation for success notification
          this.operationNotification.trackOperation({
            type: 'delete',
            employeeName: `${selectedEmployees.length} employee(s)`,
          });

          // Delete all selected employees sequentially
          // Using RxJS from() to convert array to Observable for better control
          return from(selectedEmployees).pipe(
            concatMap((employee, index) => {
              this.employeeFacade.deleteEmployee(employee.id);
              // Add delay between deletions to avoid overwhelming the server
              return index < selectedEmployees.length - 1
                ? from([true]).pipe(delay(100))
                : from([true]);
            })
          );
        })
      )
      .subscribe({
        complete: () => {
          // Success notification will be shown by setupOperationListeners
        },
      });
  }

  /**
   * Handle status change with confirmation
   * Uses Observable pattern for dialog confirmation
   */
  onChangeStatus(employee: Employee, newStatus: string) {
    const statusMessages: Record<string, string> = {
      terminated: `Are you sure you want to terminate ${employee.firstName} ${employee.lastName}? This action will deactivate their account.`,
      inactive: `Are you sure you want to deactivate ${employee.firstName} ${employee.lastName}?`,
      active: `Are you sure you want to activate ${employee.firstName} ${employee.lastName}?`,
    };

    const message =
      statusMessages[newStatus.toLowerCase()] ||
      `Change status to ${newStatus}?`;

    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: 'Change Employee Status',
      message,
      confirmText: 'Confirm',
      cancelText: 'Cancel',
      confirmVariant:
        newStatus.toLowerCase() === 'terminated' ? 'danger' : 'primary',
      icon: 'info',
    });

    confirm$
      .pipe(
        take(1),
        takeUntil(this.destroy$),
        filter((confirmed: boolean) => confirmed)
      )
      .subscribe(() => {
        // TODO: Implement status change
        this.notificationService.success(
          'Status Updated',
          `${employee.firstName} ${employee.lastName}'s status has been changed to ${newStatus}.`
        );
      });
  }

  onAddEmployee() {
    this.setActiveTab('add');
  }

  /**
   * Handle employee created event from AddEmployeeComponent
   * Don't reload or switch tabs - let the store handle state updates automatically
   */
  onEmployeeCreated() {
    // Don't reload - the store automatically adds the new employee to the list
    // No need for extra GET request
  }

  /**
   * 设置活动标签页
   */
  setActiveTab(
    tab: 'list' | 'add' | 'reports' | 'settings' | 'byDepartment'
  ): void {
    this.activeTab.set(tab);
  }

  /**
   * Handle tab change
   * Clear error state when switching to list tab (unless there's an active operation)
   */
  onTabChange(tabId: string): void {
    const newTab = tabId as
      | 'list'
      | 'add'
      | 'reports'
      | 'settings'
      | 'byDepartment';
    this.setActiveTab(newTab);

    // Clear error when switching to list tab
    // This prevents showing errors from other tabs (e.g., create employee errors)
    if (newTab === 'list') {
      // Check if there's an active operation before clearing error
      this.operationInProgress$.pipe(take(1)).subscribe(operation => {
        // Only clear error if no operation is in progress
        // If loading, the error might be from the load operation itself
        if (!operation.loading) {
          this.clearError();
        }
      });
    }
  }

  // 过滤和搜索方法
  onSearchChange(searchTerm: string) {
    this.employeeFacade.setFilters({ searchTerm });
  }

  /**
   * Handle table row click - view employee details
   */
  onTableRowClick(employee: unknown): void {
    this.onViewEmployee(employee as Employee);
  }

  /**
   * View employee hierarchy (organization chart)
   */
  onViewHierarchy(employee: Employee): void {
    this.selectedEmployeeForHierarchy.set(employee);
    this.showHierarchyModal.set(true);
  }

  /**
   * Close hierarchy modal
   */
  onCloseHierarchyModal(): void {
    this.showHierarchyModal.set(false);
    this.selectedEmployeeForHierarchy.set(null);
  }

  /**
   * Handle table sort change
   * Maps frontend column keys to backend sort field names
   */
  onTableSortChange(event: {
    column: string;
    direction: 'asc' | 'desc';
  }): void {
    // Map frontend column keys to backend sort field names
    const sortFieldMap: Record<string, string> = {
      fullName: 'firstname', // Map fullName to firstname for sorting
      status: 'employmentsstatus', // Map status to employmentsstatus (note: backend has typo)
      position: 'position',
      department: 'department',
    };

    this.sortColumn.set(event.column);
    this.sortDirection.set(event.direction);
    const backendSortField = sortFieldMap[event.column] || event.column;
    this.onSortChange(backendSortField, event.direction);
  }

  onDepartmentFilterChange(departmentId: number | null) {
    this.employeeFacade.setFilters({ departmentId });
  }

  onPositionFilterChange(positionId: number | null) {
    this.employeeFacade.setFilters({ positionId });
  }

  onStatusFilterChange(status: string) {
    this.employeeFacade.setFilters({ employmentStatus: status });
  }

  onSortChange(sortBy: string, sortDirection: 'asc' | 'desc') {
    this.employeeFacade.setFilters({
      sortBy,
      sortDescending: sortDirection === 'desc',
    });
  }

  onPageChange(page: number) {
    this.employeeFacade.setPagination({ currentPage: page });
  }

  onPageSizeChange(pageSize: number) {
    this.employeeFacade.setPagination({ pageSize });
  }

  clearFilters() {
    this.employeeFacade.clearFilters();
  }

  clearError() {
    this.employeeFacade.clearError();
  }

  /**
   * Handler for retry action in async state component
   */
  onRetryLoad = () => {
    this.currentPage$.pipe(take(1)).subscribe(page => {
      this.loadEmployees(page);
    });
  };

  /**
   * Handler for empty state action
   */
  onEmptyActionClick = () => {
    this.setActiveTab('add');
  };
}
