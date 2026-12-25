// src/app/features/employees/employee-list/employee-list.component.ts
import { Component, signal, inject, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Subject, from, Observable, combineLatest } from 'rxjs';
import {
  takeUntil,
  filter,
  take,
  switchMap,
  concatMap,
  delay,
  map,
  distinctUntilChanged,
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
  TabItem,
  TableColumn,
  TableAction,
  TableConfig,
  BadgeVariant,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { EmployeeFacade } from '@store/employee/employee.facade';
import { Employee } from 'app/contracts/employees/employee.model';
import {
  DialogService,
  NotificationService,
  LoadingService,
  OperationNotificationService,
} from '../../../Shared/services';

@Component({
  selector: 'app-employee-list',
  standalone: true,
  imports: [
    CommonModule,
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
  private destroy$ = new Subject<void>();

  // Observable streams from NgRx store
  employees$ = this.employeeFacade.filteredEmployees$;
  loading$ = this.employeeFacade.loading$;
  error$ = this.employeeFacade.error$;
  pagination$ = this.employeeFacade.pagination$;
  filters$ = this.employeeFacade.filters$;
  operationInProgress$ = this.employeeFacade.operationInProgress$;
  // Local state
  activeTab = signal<'list' | 'add' | 'reports' | 'settings' | 'byDepartment'>(
    'list'
  );
  selectedEmployeeForDetail: Employee | null = null;
  isDetailModalOpen = false;
  detailMode: 'edit' | 'view' = 'view'; // Default to view mode

  // pagination state
  totalPages$: Observable<number> = this.employeeFacade.pagination$.pipe(
    map(pagination => pagination.totalPages)
  );
  currentPage$: Observable<number> = this.employeeFacade.pagination$.pipe(
    map(pagination => pagination.currentPage)
  );
  pageSize$: Observable<number> = this.employeeFacade.pagination$.pipe(
    map(pagination => pagination.pageSize)
  );

  // if currentPage is changed, we need to update the employeesArray$ observable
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
    showFooter: true,
    showPagination: true,
    showSearch: false, // We use the header search instead
    showActions: true,
    striped: true,
    hoverable: true,
    bordered: false,
    size: 'medium',
    loading: false,
    emptyMessage: 'No employees found',
    serverSidePagination: true,
  };

  // Convert employees$ to array for table with fullName field
  // if currentPage is changed, we need to update the employeesArray$ observable
  // we can do this by subscribing to the currentPage$ observable and updating the employeesArray$ observable when the page changes
  // we can do this by subscribing to the currentPage$ observable and updating the employeesArray$ observable when the page changes
  employeesArray$ = combineLatest([
    this.employees$,
    this.currentPage$, // 只用于触发刷新
  ]).pipe(
    map(([employees, page]) => {
      console.log('🔄 employeesArray$', employees, page);

      if (!employees) return [];

      return employees.map(e => ({
        ...e,
        fullName: `${e.firstName} ${e.lastName}`,
      }));
    })
  );

  // Tab configuration - will be initialized in ngOnInit after translations are loaded
  tabs: TabItem[] = [];

  ngOnInit() {
    // Wait for translations to load before initializing tabs and table
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.initializeTabs();
        this.initializeTable();
      });

    this.currentPage$.pipe(take(1)).subscribe(page => {
      this.loadEmployees(page);
    });
    this.setupOperationListeners();
    // this.getPaginationState();
  }

  // private getPaginationState(): void {
  //   this.pagination$.pipe(
  //     take(1)
  //   ).subscribe(pagination => {
  //     this.currentPage$.(pagination.currentPage);
  //     this.totalPages$.set(pagination.totalPages);
  //   });
  // }
  /**
   * Initialize tabs with translations
   */
  private initializeTabs(): void {
    this.tabs = [
      {
        id: 'list',
        label: this.translationService.translate('employees.tabs.list'),
        icon: 'list',
      },
      {
        id: 'add',
        label: this.translationService.translate('employees.tabs.add'),
        icon: 'person_add',
      },
      {
        id: 'byDepartment',
        label: this.translationService.translate('employees.tabs.search'),
        icon: 'search',
      },
      {
        id: 'reports',
        label: this.translationService.translate('employees.tabs.reports'),
        icon: 'assessment',
      },
      {
        id: 'settings',
        label: this.translationService.translate('employees.tabs.settings'),
        icon: 'settings',
      },
    ];
  }

  // Removed ngAfterViewInit - templates are now accessed via ContentChild in base-table component

  /**
   * Initialize table columns and actions
   */
  private initializeTable(): void {
    // Configure table columns with templateKey for ContentChild lookup
    this.tableColumns = [
      {
        key: 'avatar',
        label: '',
        width: '60px',
        align: 'center',
        type: 'custom',
        templateKey: 'avatar', // Matches ContentChild reference name
        sortable: false,
      },
      {
        key: 'fullName',
        label: this.translationService.translate('employees.columns.name'),
        width: '250px', // Increased width to prevent text truncation
        align: 'left',
        type: 'text',
        sortable: true, // Will be mapped to 'firstname' in onTableSortChange
      },
      {
        key: 'position',
        label: this.translationService.translate('employees.columns.position'),
        width: '150px',
        align: 'left',
        type: 'text',
        sortable: true,
      },
      {
        key: 'department',
        label: this.translationService.translate(
          'employees.columns.department'
        ),
        width: '150px',
        align: 'left',
        type: 'text',
        sortable: true,
      },
      {
        key: 'status',
        label: this.translationService.translate('employees.columns.status'),
        width: '120px',
        align: 'center',
        type: 'custom',
        templateKey: 'status', // Matches ContentChild reference name
        sortable: true, // Will be mapped to 'employmentsstatus' in onTableSortChange
      },
      {
        key: 'email',
        label: this.translationService.translate('employees.columns.email'),
        width: '200px',
        align: 'left',
        type: 'text',
        sortable: true,
      },
      {
        key: 'phone',
        label: this.translationService.translate('employees.columns.phone'),
        width: '140px',
        align: 'left',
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
   * Get status variant for badge
   */
  getStatusVariant(status: string): BadgeVariant {
    switch (status?.toLowerCase()) {
      case 'active':
        return 'success';
      case 'inactive':
        return 'warning';
      case 'terminated':
        return 'danger';
      default:
        return 'primary';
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
    console.log('🔄 Loading employees...');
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
      email: 'email',
    };

    const backendSortField = sortFieldMap[event.column] || event.column;
    this.onSortChange(backendSortField, event.direction);
  }

  /**
   * Handle table page change
   */
  // why does this method call loadEmployees() and where?

  onTablePageChange(page: number): void {
    this.onPageChange(page);
  }

  /**
   * Toggle between table and card view
   */
  toggleViewMode(): void {
    this.viewMode.set(this.viewMode() === 'table' ? 'card' : 'table');
  }

  /**
   * Get view mode icon
   */
  getViewModeIcon(): string {
    return this.viewMode() === 'table' ? 'view_module' : 'table_view';
  }

  /**
   * Get view mode label
   */
  getViewModeLabel(): string {
    return this.viewMode() === 'table' ? 'Card View' : 'Table View';
  }

  onDepartmentFilterChange(department: string) {
    this.employeeFacade.setFilters({ department });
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
