// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/positions/position-list/position-list.component.ts
import { Component, signal, inject, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { Subject, Observable } from 'rxjs';
import {
  takeUntil,
  filter,
  take,
  map,
  distinctUntilChanged,
} from 'rxjs/operators';
import { PositionCardComponent } from '../position-card/position-card.component';
import { AddPositionComponent } from '../add-position/add-position.component';
import { PositionDetailComponent } from '../position-detail/position-detail.component';
import {
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseBadgeComponent,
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
import { LocaleService } from '@core/services/locale.service';
import { DepartmentService } from '@core/services/department.service';
import { PositionFacade } from '@store/position/position.facade';
import { Position } from 'app/contracts/positions/position.model';
import {
  DialogService,
  OperationNotificationService,
} from '../../../Shared/services';
import { loadFilterOptions } from '../../../Shared/utils/filter-options';

@Component({
  selector: 'app-position-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    PositionCardComponent,
    AddPositionComponent,
    PositionDetailComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseSelectComponent,
    BasePaginationComponent,
    BaseViewSwitchComponent,
    TranslatePipe,
  ],
  templateUrl: './position-list.component.html',
  styleUrls: ['./position-list.component.scss'],
})
export class PositionListComponent implements OnInit, OnDestroy {
  private positionFacade = inject(PositionFacade);
  private dialogService = inject(DialogService);
  private operationNotification = inject(OperationNotificationService);
  private translationService = inject(TranslationService);
  private localeService = inject(LocaleService);
  private departmentService = inject(DepartmentService);
  private destroy$ = new Subject<void>();

  // Observable streams from NgRx store
  positions$ = this.positionFacade.positions$;
  loading$ = this.positionFacade.loading$;
  error$ = this.positionFacade.error$;
  pagination$ = this.positionFacade.pagination$;
  filters$ = this.positionFacade.filters$;
  operationInProgress$ = this.positionFacade.operationInProgress$;
  totalItems$: Observable<number> = this.pagination$.pipe(
    map(pagination => pagination.totalItems)
  );

  // Local state
  activeTab = signal<'list' | 'add'>('list');
  selectedPositionForDetail: Position | null = null;
  isDetailModalOpen = false;
  detailMode: 'edit' | 'view' = 'view';

  // Filters
  searchConfig: SearchConfig = {};
  // Departments are searched on the server, which returns at most 100 at a time
  departmentOptions = signal<SelectOption[]>([]);
  departmentSearch$ = new Subject<string>();
  roleTypeOptions: SelectOption[] = [];
  private filters = toSignal(this.filters$, { requireSync: true });

  // Current sort, as shown in the table header
  sortColumn = signal('title');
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
      allLabel: () =>
        this.translationService.translate('positions.filters.allDepartments'),
      options: this.departmentOptions,
      selectedId: () => this.filters().departmentId,
      destroy$: this.destroy$,
    });
    this.positionFacade.resetState(); // The filters of the last visit are gone
    this.loadPositions();
    this.setupOperationListeners();
  }

  /**
   * Initialize the search and filters with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);

    this.searchConfig = {
      placeholder: t('positions.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.roleTypeOptions = [
      { value: null, label: t('positions.filters.allRoles') },
      ...[true, false].map(value => ({
        value,
        label: t(this.getRoleTypeLabelKey(value)),
      })),
    ];
  }

  /**
   * Initialize table columns and actions
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'title',
        label: this.translationService.translate('positions.columns.title'),
        width: '30%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'departmentName',
        label: this.translationService.translate(
          'positions.columns.department'
        ),
        width: '22%',
        type: 'text',
        sortable: false,
      },
      {
        key: 'level',
        label: this.translationService.translate('positions.columns.level'),
        width: '10%',
        type: 'number',
        sortable: true,
      },
      {
        key: 'isManagement',
        label: this.translationService.translate('positions.columns.roleType'),
        width: '16%',
        type: 'custom',
        templateKey: 'isManagement', // Matches ContentChild reference name
        sortable: false,
      },
      {
        key: 'salaryRange',
        label: this.translationService.translate(
          'positions.columns.salaryRange'
        ),
        width: '22%',
        align: 'right',
        type: 'custom',
        templateKey: 'salary', // Matches ContentChild reference name
        sortable: true,
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('table.actions.view'),
        icon: 'visibility',
        variant: 'primary',
        showLabel: false,
        onClick: (position: unknown) => {
          this.onViewPosition(position as Position);
        },
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'warning',
        showLabel: false,
        onClick: (position: unknown) => {
          this.onEditPosition(position as Position);
        },
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: (position: unknown) => {
          this.onDeletePosition(position as Position);
        },
      },
    ];
  }

  getRoleTypeLabelKey(isManagement: boolean): string {
    return isManagement
      ? 'positions.roleTypes.management'
      : 'positions.roleTypes.individual';
  }

  getSalaryRange({ minSalary, maxSalary }: Position): string {
    if (!minSalary && !maxSalary) return '—';
    if (!maxSalary) return `≥ ${this.localeService.formatAmount(minSalary!)}`;
    if (!minSalary) return `≤ ${this.localeService.formatAmount(maxSalary)}`;
    return `${this.localeService.formatAmount(minSalary)} – ${this.localeService.formatNumber(maxSalary, { maximumFractionDigits: 0 })}`;
  }

  onDepartmentFilterChange(departmentId: number | null) {
    this.positionFacade.setFilters({ departmentId });
  }

  onRoleTypeFilterChange(isManagement: boolean | null) {
    this.positionFacade.setFilters({ isManagement });
  }

  /**
   * Handle table row click - view position details
   */
  onTableRowClick(position: unknown): void {
    this.onViewPosition(position as Position);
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
      title: 'Title',
      level: 'Level',
      salaryRange: 'MinSalary',
    };

    this.sortColumn.set(event.column);
    this.sortDirection.set(event.direction);
    this.positionFacade.setFilters({
      sortBy: sortFieldMap[event.column] || event.column,
      sortDescending: event.direction === 'desc',
    });
  }

  onPageChange(page: number): void {
    this.positionFacade.setPagination({ currentPage: page });
  }

  onPageSizeChange(pageSize: number): void {
    this.positionFacade.setPagination({ currentPage: 1, pageSize });
  }

  private setupOperationListeners(): void {
    this.operationNotification.setup({
      error$: this.positionFacade.error$,
      operationInProgress$: this.positionFacade.operationInProgress$,
      destroy$: this.destroy$,
      autoShowLoading: true,
    });
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadPositions() {
    this.positionFacade.loadPositions();
  }

  onEditPosition(position: Position) {
    this.positionFacade.selectPosition(position);
    this.selectedPositionForDetail = position;
    this.detailMode = 'edit';
    this.isDetailModalOpen = true;
  }

  onDeletePosition(position: Position) {
    const positionTitle = position.title;

    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: this.translationService.translate('positions.delete.confirmTitle'),
      message: this.translationService.translate(
        'positions.delete.confirmMessage',
        { name: positionTitle }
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
        this.operationNotification.trackOperation({
          type: 'delete',
          employeeName: positionTitle,
        });

        this.positionFacade.deletePosition(position.id);
      });
  }

  onViewPosition(position: Position) {
    this.positionFacade.selectPosition(position);
    this.selectedPositionForDetail = position;
    this.detailMode = 'view';
    this.isDetailModalOpen = true;
  }

  onCloseDetailModal() {
    this.isDetailModalOpen = false;
    this.selectedPositionForDetail = null;
    this.detailMode = 'view';
  }

  onPositionUpdated() {
    // Effect will handle reload automatically
  }

  onPositionCreated() {
    // Don't reload - the store automatically adds the new position to the list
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
    this.positionFacade.setFilters({ searchTerm });
  }

  clearError() {
    this.positionFacade.clearError();
  }

  onRetryLoad = () => {
    this.loadPositions();
  };

  onEmptyActionClick = () => {
    this.setActiveTab('add');
  };
}
