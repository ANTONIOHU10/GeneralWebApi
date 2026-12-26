// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-list/contract-list.component.ts
import { Component, signal, inject, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, Subscription, Observable, BehaviorSubject } from 'rxjs';
import {
  takeUntil,
  filter,
  take,
  catchError,
  distinctUntilChanged,
  map,
  switchMap,
} from 'rxjs/operators';
import { ContractCardComponent } from '../contract-card/contract-card.component';
import { AddContractComponent } from '../add-contract/add-contract.component';
import { ContractDetailComponent } from '../contract-detail/contract-detail.component';
import { SubmitContractApprovalComponent } from '../submit-contract-approval/submit-contract-approval.component';
import {
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseAvatarComponent,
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
import {
  Contract,
  CONTRACT_STATUSES,
  CONTRACT_TYPES,
} from 'app/contracts/contracts/contract.model';
import { DialogService, NotificationService } from '../../../Shared/services';
import { ContractService } from '../../../core/services/contract.service';
import { of } from 'rxjs';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { getInitials } from '../../../Shared/utils/initials';
import {
  getContractStatusLabelKey,
  getContractStatusVariant,
  getContractTypeLabelKey,
} from '../contract-status';

@Component({
  selector: 'app-contract-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ContractCardComponent,
    AddContractComponent,
    ContractDetailComponent,
    SubmitContractApprovalComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseSelectComponent,
    BasePaginationComponent,
    BaseViewSwitchComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-list.component.html',
  styleUrls: ['./contract-list.component.scss'],
})
export class ContractListComponent implements OnInit, OnDestroy {
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private contractService = inject(ContractService);
  private translationService = inject(TranslationService);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  // Local state
  contracts$ = new BehaviorSubject<Contract[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Pagination state
  totalItems = signal(0);
  totalPages = signal(1);
  currentPage = signal(1);
  pageSize = signal(10);
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  // Sorting state
  sortBy = signal<string>('startDate');
  sortDescending = signal<boolean>(true);

  // Local state
  activeTab = signal<'list' | 'add' | 'submit-approval'>('list');
  addForEmployeeId: number | null = null;
  selectedContractForDetail: Contract | null = null;
  isDetailModalOpen = false;
  detailMode: 'edit' | 'view' = 'view';

  // Filters
  searchTerm = signal<string>('');
  contractType = signal<string>('');
  status = signal<string>('');
  searchConfig: SearchConfig = {};
  typeOptions: SelectOption[] = [];
  statusOptions: SelectOption[] = [];

  readonly getStatusVariant = getContractStatusVariant;
  readonly getStatusLabelKey = getContractStatusLabelKey;
  readonly getTypeLabelKey = getContractTypeLabelKey;
  readonly getInitials = getInitials;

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
    emptyMessage: 'No contracts found',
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

    this.loadContracts();
    this.openLinkedContract();

    // Employees link to the add view
    const params = this.route.snapshot.queryParamMap;
    if (params.get('view') === 'add') {
      this.addForEmployeeId = Number(params.get('employeeId')) || null;
      this.setActiveTab('add');
      this.router.navigate([], { relativeTo: this.route, replaceUrl: true });
    }
  }

  /**
   * Open the contract of a link such as ?contractId=16, used by notifications
   */
  private openLinkedContract(): void {
    this.route.queryParamMap
      .pipe(
        map(params => params.get('contractId')),
        filter(id => !!id),
        switchMap(id =>
          this.contractService.getContractById(id!).pipe(
            catchError(error => {
              this.notificationService.error(
                this.translationService.translate('contracts.openFailed', {
                  id: id!,
                }),
                error.message,
                { duration: 5000 }
              );
              this.removeContractLink();
              return of(null);
            })
          )
        ),
        takeUntil(this.destroy$)
      )
      .subscribe(contract => {
        if (contract) this.onViewContract(contract);
      });
  }

  // The same link must work again after the contract was closed
  private removeContractLink(): void {
    if (this.route.snapshot.queryParamMap.has('contractId')) {
      this.router.navigate([], { relativeTo: this.route, replaceUrl: true });
    }
  }

  /**
   * Initialize the search and filters with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('contracts.searchPlaceholder'),
      debounceTime: 300,
      minLength: 1,
      showClearButton: true,
      showSearchButton: true,
    };
    this.typeOptions = [
      { value: '', label: t('contracts.filters.allTypes') },
      ...CONTRACT_TYPES.map(({ value }) => ({
        value,
        label: t(this.getTypeLabelKey(value)),
      })),
    ];
    this.statusOptions = [
      { value: '', label: t('contracts.filters.anyStatus') },
      ...CONTRACT_STATUSES.map(({ value }) => ({
        value,
        label: t(this.getStatusLabelKey(value)),
      })),
    ];
  }

  // Removed ngAfterViewInit - templates are now accessed via ContentChild in base-table component

  /**
   * Initialize table columns and actions
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'employeeName',
        label: this.translationService.translate('contracts.columns.employee'),
        width: '28%',
        align: 'left',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'contractType',
        label: this.translationService.translate(
          'contracts.columns.contractType'
        ),
        width: '18%',
        align: 'left',
        type: 'custom',
        templateKey: 'type',
        sortable: true,
      },
      {
        key: 'startDate',
        label: this.translationService.translate('contracts.columns.startDate'),
        width: '14%',
        align: 'left',
        type: 'date',
        sortable: true,
      },
      {
        key: 'endDate',
        label: this.translationService.translate('contracts.columns.endDate'),
        width: '14%',
        align: 'left',
        type: 'date',
        emptyText: this.translationService.translate('contracts.noEndDate'),
        sortable: true,
      },
      {
        key: 'status',
        label: this.translationService.translate('contracts.columns.status'),
        width: '14%',
        align: 'left',
        type: 'custom',
        templateKey: 'status', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'salary',
        label: this.translationService.translate('contracts.columns.salary'),
        width: '12%',
        align: 'right',
        type: 'currency',
        sortable: true,
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('table.actions.view'),
        icon: 'visibility',
        variant: 'primary',
        showLabel: false,
        onClick: (contract: unknown) => {
          this.onViewContract(contract as Contract);
        },
      },
      {
        label: this.translationService.translate('table.actions.edit'),
        icon: 'edit',
        variant: 'warning',
        showLabel: false,
        onClick: (contract: unknown) => {
          this.onEditContract(contract as Contract);
        },
      },
      {
        label: this.translationService.translate('table.actions.delete'),
        icon: 'delete',
        variant: 'danger',
        showLabel: false,
        onClick: (contract: unknown) => {
          this.onDeleteContract(contract as Contract);
        },
      },
    ];
  }

  /**
   * Translation key of the page title
   */
  viewTitle(): string {
    switch (this.activeTab()) {
      case 'add':
        return 'contracts.tabs.add';
      case 'submit-approval':
        return 'contracts.tabs.submitApproval';
      default:
        return 'contracts.title';
    }
  }

  /**
   * Handle table row click - view contract details
   */
  onTableRowClick(contract: unknown): void {
    this.onViewContract(contract as Contract);
  }

  /**
   * Handle table sort change
   */
  onTableSortChange(event: {
    column: string;
    direction: 'asc' | 'desc';
  }): void {
    this.sortBy.set(event.column);
    this.sortDescending.set(event.direction === 'desc');
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.loadContracts();
  }

  onPageSizeChange(pageSize: number) {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  onSearchChange(searchTerm: string) {
    this.searchTerm.set(searchTerm);
    this.loadFirstPage();
  }

  onTypeFilterChange(contractType: string) {
    this.contractType.set(contractType);
    this.loadFirstPage();
  }

  onStatusFilterChange(status: string) {
    this.status.set(status);
    this.loadFirstPage();
  }

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.loadContracts();
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadContracts() {
    this.loading$.next(true);
    this.error$.next(null);

    const params = {
      pageNumber: this.currentPage(),
      pageSize: this.pageSize(),
      searchTerm: this.searchTerm().trim() || undefined,
      contractType: this.contractType() || undefined,
      status: this.status() || undefined,
      sortBy: this.sortBy(),
      sortDescending: this.sortDescending(),
    };

    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.contractService
      .getContracts(params)
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          const errorMessage = error.message || 'Failed to load contracts';
          this.error$.next(errorMessage);
          this.loading$.next(false);
          this.notificationService.error('Load Failed', errorMessage, {
            duration: 5000,
            persistent: false,
            autoClose: true,
          });
          return of(null);
        })
      )
      .subscribe({
        next: response => {
          if (response?.data) {
            const pagination = (
              response as {
                pagination?: { totalItems: number; totalPages: number };
              }
            ).pagination;
            this.totalItems.set(pagination?.totalItems ?? response.data.length);
            this.totalPages.set(pagination?.totalPages || 1);

            // The last row of the last page is gone: show the page before
            if (!response.data.length && this.currentPage() > 1) {
              this.onPageChange(
                Math.min(this.currentPage() - 1, this.totalPages())
              );
              return;
            }
            this.contracts$.next(response.data);
            this.loading$.next(false);
          } else {
            this.contracts$.next([]);
            this.loading$.next(false);
          }
        },
      });
  }

  onEditContract(contract: Contract) {
    this.selectedContractForDetail = contract;
    this.detailMode = 'edit';
    this.isDetailModalOpen = true;
  }

  onDeleteContract(contract: Contract) {
    const employeeName = contract.employeeName || 'Unknown';

    const confirm$: Observable<boolean> = this.dialogService.confirm({
      title: this.translationService.translate('common.deleteConfirm.title'),
      message: this.translationService.translate(
        'contracts.delete.confirmMessage',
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
        this.loading$.next(true);

        this.contractService
          .deleteContract(contract.id)
          .pipe(
            takeUntil(this.destroy$),
            catchError(error => {
              this.loading$.next(false);
              this.notificationService.error(
                'Delete Failed',
                error.message || 'Failed to delete contract',
                { duration: 5000, persistent: false, autoClose: true }
              );
              return of(null);
            })
          )
          .subscribe({
            next: () => {
              // Reload contracts after successful deletion
              this.loadContracts();
              this.notificationService.success(
                'Contract Deleted',
                `Contract for ${employeeName} has been deleted successfully`,
                { duration: 3000, autoClose: true }
              );
            },
          });
      });
  }

  onViewContract(contract: Contract) {
    this.selectedContractForDetail = contract;
    this.detailMode = 'view';
    this.isDetailModalOpen = true;
  }

  onCloseDetailModal() {
    this.isDetailModalOpen = false;
    this.selectedContractForDetail = null;
    this.detailMode = 'view';
    this.removeContractLink();
  }

  onContractUpdated(contract: Contract) {
    // Update contract in local state
    const currentContracts = this.contracts$.value;
    const updatedContracts = currentContracts.map(c =>
      c.id === contract.id ? contract : c
    );
    this.contracts$.next(updatedContracts);
  }

  onContractCreated() {
    // Reload contracts
    this.loadContracts();
    // Switch to list tab
    this.setActiveTab('list');
  }

  setActiveTab(tab: 'list' | 'add' | 'submit-approval'): void {
    if (tab === 'list') this.addForEmployeeId = null;
    this.activeTab.set(tab);
  }

  onApprovalSubmitted(): void {
    // Reload contracts to reflect status changes
    this.loadContracts();
    // Switch to list tab
    this.setActiveTab('list');
  }

  clearError() {
    this.error$.next(null);
  }

  onRetryLoad = () => {
    this.loadContracts();
  };

  onEmptyActionClick = () => {
    this.setActiveTab('add');
  };
}
