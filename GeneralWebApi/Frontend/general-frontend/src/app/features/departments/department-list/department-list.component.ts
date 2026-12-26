// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/departments/department-list/department-list.component.ts
import { Component, signal, inject, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, Observable } from 'rxjs';
import {
  takeUntil,
  filter,
  take,
  map,
  distinctUntilChanged,
} from 'rxjs/operators';
import { DepartmentCardComponent } from '../department-card/department-card.component';
import { AddDepartmentComponent } from '../add-department/add-department.component';
import { DepartmentDetailComponent } from '../department-detail/department-detail.component';
import {
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseButtonComponent,
  BaseSelectComponent,
  BasePaginationComponent,
  BaseViewSwitchComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableAction,
  TableConfig,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { DepartmentFacade } from '@store/department/department.facade';
import { Department } from 'app/contracts/departments/department.model';
import {
  DialogService,
  OperationNotificationService,
} from '../../../Shared/services';

@Component({
  selector: 'app-department-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    DepartmentCardComponent,
    AddDepartmentComponent,
    DepartmentDetailComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseButtonComponent,
    BaseSelectComponent,
    BasePaginationComponent,
    BaseViewSwitchComponent,
    TranslatePipe,
  ],
  templateUrl: './department-list.component.html',
  styleUrls: ['./department-list.component.scss'],
})
export class DepartmentListComponent implements OnInit, OnDestroy {
  private departmentFacade = inject(DepartmentFacade);
  private dialogService = inject(DialogService);
  private operationNotification = inject(OperationNotificationService);
  private translationService = inject(TranslationService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroy$ = new Subject<void>();

  // Observable streams from NgRx store
  departments$ = this.departmentFacade.departments$;
  loading$ = this.departmentFacade.loading$;
  error$ = this.departmentFacade.error$;
  pagination$ = this.departmentFacade.pagination$;
  filters$ = this.departmentFacade.filters$;
  operationInProgress$ = this.departmentFacade.operationInProgress$;
  totalItems$: Observable<number> = this.pagination$.pipe(
    map(pagination => pagination.totalItems)
  );

  // Local state
  activeTab = signal<'list' | 'add'>('list');
  // From the URL (?departmentId=16), so links and the back button work
  openDepartmentId = signal<string | null>(null);
  startWithEdit = false;

  // Filters
  searchConfig: SearchConfig = {};
  levelOptions: SelectOption[] = [];

  // Current sort, as shown in the table header
  sortColumn = signal('name');
  sortDirection = signal<'asc' | 'desc'>('asc');

  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  // View mode: 'table' or 'card'
  viewMode = signal<'table' | 'card'>('table');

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
    serverSidePagination: true,
    actionsMenu: true,
  };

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

    this.departmentFacade.resetState(); // The filters of the last visit are gone
    this.loadDepartments();
    this.setupOperationListeners();

    this.route.queryParamMap
      .pipe(takeUntil(this.destroy$))
      .subscribe(params => {
        // The back button restores the state too, but should open the view
        const navigation = this.router.getCurrentNavigation();
        this.startWithEdit =
          navigation?.trigger === 'imperative' &&
          !!navigation.extras.state?.['edit'];
        this.openDepartmentId.set(params.get('departmentId'));
      });
  }

  /**
   * Initialize the search and filters with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);

    this.searchConfig = {
      placeholder: t('departments.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.levelOptions = [
      { value: null, label: t('departments.filters.allLevels') },
      ...[1, 2, 3].map(level => ({
        value: level,
        label: this.translationService.translate('departments.levelNumber', {
          level,
        }),
      })),
    ];
  }

  /**
   * Initialize table columns and actions
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'name',
        label: this.translationService.translate('departments.columns.name'),
        width: '28%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'code',
        label: this.translationService.translate('departments.columns.code'),
        width: '16%',
        type: 'code',
        sortable: true,
      },
      {
        key: 'parentDepartmentName',
        label: this.translationService.translate(
          'departments.columns.parentDepartment'
        ),
        width: '20%',
        type: 'text',
        sortable: false,
      },
      {
        key: 'level',
        label: this.translationService.translate('departments.columns.level'),
        width: '8%',
        type: 'number',
        sortable: true,
      },
      {
        key: 'description',
        label: this.translationService.translate(
          'departments.columns.description'
        ),
        width: '28%',
        type: 'text',
        muted: true,
        sortable: false,
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('table.actions.view'),
        icon: 'visibility',
        variant: 'primary',
        showLabel: false,
        onClick: (department: unknown) => {
          this.onViewDepartment(department as Department);
        },
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'warning',
        showLabel: false,
        onClick: (department: unknown) => {
          this.onEditDepartment(department as Department);
        },
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: (department: unknown) => {
          this.onDeleteDepartment(department as Department);
        },
      },
    ];
  }

  /**
   * The departments above, from the path: /TRN049/OPS699/ADM06226 -> TRN049 / OPS699
   */
  getParentPath(department: Department): string {
    const parents = (department.path ?? '')
      .split('/')
      .filter(code => code && code !== department.code);
    return department.level > 1 && parents.length
      ? parents.join(' / ')
      : department.parentDepartmentName ||
          this.translationService.translate('departments.topLevel');
  }

  onLevelFilterChange(level: number | null) {
    this.departmentFacade.setFilters({ level });
  }

  /**
   * Handle table row click - view department details
   */
  onTableRowClick(department: unknown): void {
    this.onViewDepartment(department as Department);
  }

  /**
   * Handle table sort change
   * Maps frontend column keys to backend sort field names
   */
  onTableSortChange(event: {
    column: string;
    direction: 'asc' | 'desc';
  }): void {
    const sortFieldMap: Record<string, string> = {
      name: 'Name',
      code: 'Code',
      level: 'Level',
    };

    this.sortColumn.set(event.column);
    this.sortDirection.set(event.direction);
    this.departmentFacade.setFilters({
      sortBy: sortFieldMap[event.column] || event.column,
      sortDescending: event.direction === 'desc',
    });
  }

  onPageChange(page: number): void {
    this.departmentFacade.setPagination({ currentPage: page });
  }

  onPageSizeChange(pageSize: number): void {
    this.departmentFacade.setPagination({ currentPage: 1, pageSize });
  }

  private setupOperationListeners(): void {
    this.operationNotification.setup({
      error$: this.departmentFacade.error$,
      operationInProgress$: this.departmentFacade.operationInProgress$,
      destroy$: this.destroy$,
      autoShowLoading: true,
    });
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadDepartments() {
    this.departmentFacade.loadDepartments();
  }

  onEditDepartment(department: Department) {
    this.openPanel(department, true);
  }

  onDeleteDepartment(department: Department) {
    const departmentName = department.name;

    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: this.translationService.translate('common.deleteConfirm.title'),
      message: this.translationService.translate(
        'departments.delete.confirmMessage',
        { name: departmentName }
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
        this.closePanel();
        this.operationNotification.trackOperation({
          type: 'delete',
          employeeName: departmentName,
        });

        this.departmentFacade.deleteDepartment(department.id);
      });
  }

  onViewDepartment(department: Department) {
    this.openPanel(department, false);
  }

  private openPanel(department: Department, edit: boolean): void {
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { departmentId: department.id },
      state: { edit },
    });
  }

  closePanel(): void {
    if (this.openDepartmentId() !== null) {
      this.router.navigate([], { relativeTo: this.route, replaceUrl: true });
    }
  }

  onDepartmentCreated() {
    // Don't reload - the store automatically adds the new department to the list
  }

  setActiveTab(tab: 'list' | 'add'): void {
    this.activeTab.set(tab);
  }

  onTabChange(tab: 'list' | 'add'): void {
    this.setActiveTab(tab);

    // Don't show errors of the add view in the list
    if (tab === 'list') {
      this.operationInProgress$.pipe(take(1)).subscribe(operation => {
        if (!operation.loading) {
          this.clearError();
        }
      });
    }
  }

  onSearchChange(searchTerm: string) {
    this.departmentFacade.setFilters({ searchTerm });
  }

  clearError() {
    this.departmentFacade.clearError();
  }

  onRetryLoad = () => {
    this.loadDepartments();
  };

  onEmptyActionClick = () => {
    this.setActiveTab('add');
  };
}
