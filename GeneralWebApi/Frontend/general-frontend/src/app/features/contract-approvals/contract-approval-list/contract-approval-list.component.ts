// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/contract-approval-list/contract-approval-list.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  computed,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BehaviorSubject, of, Subject, Subscription } from 'rxjs';
import {
  catchError,
  filter,
  takeUntil,
  distinctUntilChanged,
} from 'rxjs/operators';
import {
  BasePrivatePageContainerComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseTabsComponent,
  BaseAvatarComponent,
  BaseBadgeComponent,
  BasePaginationComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TabItem,
  TableColumn,
  TableAction,
  TableConfig,
} from '../../../Shared/components/base';
import { BasePromptDialogComponent } from '../../../Shared/components/base/base-prompt-dialog/base-prompt-dialog.component';
import { NotificationService } from '../../../Shared/services';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  ContractApproval,
  ApprovalActionRequest,
  RejectionActionRequest,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { ContractApprovalDetailComponent } from '../contract-approval-detail/contract-approval-detail.component';
import { ContractApprovalService } from '../../../core/services/contract-approval.service';
import { ApprovalProgressComponent } from '../approval-progress/approval-progress.component';
import {
  APPROVAL_STATUSES,
  getApprovalStatusLabelKey,
  getApprovalStatusVariant,
  getFinishedSteps,
} from '../approval-status';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import { CONTRACT_TYPES } from 'app/contracts/contracts/contract.model';
import { getInitials } from '../../../Shared/utils/initials';

@Component({
  selector: 'app-contract-approval-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseTabsComponent,
    BaseAvatarComponent,
    BaseBadgeComponent,
    BasePaginationComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    ApprovalProgressComponent,
    ContractApprovalDetailComponent,
    BasePromptDialogComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-approval-list.component.html',
  styleUrls: ['./contract-approval-list.component.scss'],
})
export class ContractApprovalListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private contractApprovalService = inject(ContractApprovalService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;
  private countRequest?: Subscription;

  approvals$ = new BehaviorSubject<ContractApproval[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // Filters
  searchTerm = signal('');
  contractType = signal('');
  status = signal('Pending'); // 'All' or one of the statuses
  searchConfig: SearchConfig = {};
  typeOptions: SelectOption[] = [];

  // Tabs with the number of approvals of each status
  private statusLabels = signal<Record<string, string>>({});
  private statusCounts = signal<Record<string, number> | null>(null);
  statusTabs = computed<TabItem[]>(() => {
    const counts = this.statusCounts();
    return Object.entries(this.statusLabels()).map(([id, label]) => ({
      id,
      label,
      badge:
        counts === null
          ? undefined
          : id === 'All'
            ? Object.values(counts).reduce((sum, count) => sum + count, 0)
            : (counts[id] ?? 0),
    }));
  });

  readonly getStatusVariant = getApprovalStatusVariant;
  readonly getStatusLabelKey = getApprovalStatusLabelKey;
  readonly getTypeLabelKey = getContractTypeLabelKey;
  readonly getFinishedSteps = getFinishedSteps;
  readonly getInitials = getInitials;

  selectedApproval: ContractApproval | null = null;
  isDetailModalOpen = false;

  // Pagination state
  totalItems = signal(0);
  totalPages = signal(1);
  currentPage = signal(1);
  pageSize = signal(10);
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  tableColumns: TableColumn[] = [];
  tableActions: TableAction[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: true,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
    actionsMenu: true,
  };

  /**
   * Initialize the search, filter and tabs with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('contractApprovals.searchPlaceholder'),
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
    this.statusLabels.set({
      ...Object.fromEntries(
        APPROVAL_STATUSES.map(value => [
          value,
          t(this.getStatusLabelKey(value)),
        ])
      ),
      All: t('contractApprovals.allStatuses'),
    });
  }

  /**
   * Initialize table columns and actions with translations
   */
  private initializeTableConfig(): void {
    this.tableColumns = [
      {
        key: 'contractEmployeeName',
        label: this.translationService.translate(
          'contractApprovals.columns.employee'
        ),
        sortable: false,
        width: '30%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
      },
      {
        key: 'contractType',
        label: this.translationService.translate(
          'contractApprovals.columns.contractType'
        ),
        sortable: false,
        width: '20%',
        type: 'custom',
        templateKey: 'type',
      },
      {
        key: 'status',
        label: this.translationService.translate(
          'contractApprovals.columns.status'
        ),
        sortable: false,
        width: '16%',
        type: 'custom',
        templateKey: 'status',
      },
      {
        key: 'currentApprovalLevel',
        label: this.translationService.translate(
          'contractApprovals.columns.progress'
        ),
        sortable: false,
        width: '18%',
        type: 'custom',
        templateKey: 'progress',
      },
      {
        key: 'requestedAt',
        label: this.translationService.translate(
          'contractApprovals.columns.requestedAt'
        ),
        sortable: false,
        type: 'date',
        width: '16%',
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate(
          'contractApprovals.actions.view'
        ),
        icon: 'visibility',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onView(item as ContractApproval),
      },
      {
        label: this.translationService.translate(
          'contractApprovals.actions.approve'
        ),
        icon: 'check',
        variant: 'primary',
        showLabel: false,
        onClick: item => this.onApprove(item as ContractApproval),
        visible: item => (item as ContractApproval).status === 'Pending',
      },
      {
        label: this.translationService.translate(
          'contractApprovals.actions.reject'
        ),
        icon: 'close',
        variant: 'danger',
        showLabel: false,
        onClick: item => this.onReject(item as ContractApproval),
        visible: item => (item as ContractApproval).status === 'Pending',
      },
    ];
  }

  ngOnInit(): void {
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
        this.initializeTableConfig();
      });

    this.loadApprovals();
  }

  loadApprovals(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadStatusCounts();

    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.contractApprovalService
      .getApprovals({
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
        searchTerm: this.searchTerm().trim() || undefined,
        status: this.status() === 'All' ? undefined : this.status(),
        contractType: this.contractType() || undefined,
      })
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          const errorMessage = error.message || 'Failed to load approvals';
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
            this.approvals$.next(response.data);
          } else {
            this.approvals$.next([]);
          }
          this.loading$.next(false);
        },
      });
  }

  private loadStatusCounts(): void {
    this.countRequest?.unsubscribe();
    this.countRequest = this.contractApprovalService
      .getStatusCounts({
        searchTerm: this.searchTerm().trim() || undefined,
        contractType: this.contractType() || undefined,
      })
      .pipe(
        takeUntil(this.destroy$),
        catchError(() => of(null)) // The tabs also work without numbers
      )
      .subscribe(counts => this.statusCounts.set(counts));
  }

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.loadApprovals();
  }

  onSearchChange(searchTerm: string): void {
    this.searchTerm.set(searchTerm);
    this.loadFirstPage();
  }

  onStatusChange(status: string): void {
    this.status.set(status);
    this.loadFirstPage();
  }

  onTypeFilterChange(contractType: string): void {
    this.contractType.set(contractType);
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.loadApprovals();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  onView(approval: ContractApproval): void {
    this.selectedApproval = approval;
    this.isDetailModalOpen = true;
  }

  showApproveDialog = signal<{ approval: ContractApproval | null }>({
    approval: null,
  });
  showRejectDialog = signal<{ approval: ContractApproval | null }>({
    approval: null,
  });

  // Computed dialog configs
  approveDialogConfig = computed(() => {
    const approval = this.showApproveDialog().approval;
    const employeeName = approval?.contractEmployeeName || 'this contract';
    return {
      title: this.translationService.translate(
        'contractApprovals.dialog.approveTitle'
      ),
      message: this.translationService.translate(
        'contractApprovals.dialog.approveMessage',
        { name: employeeName }
      ),
      label: this.translationService.translate(
        'contractApprovals.dialog.approveLabel'
      ),
      placeholder: this.translationService.translate(
        'contractApprovals.dialog.approvePlaceholder'
      ),
      confirmText: this.translationService.translate(
        'contractApprovals.actions.approve'
      ),
      cancelText: this.translationService.translate('common.cancel'),
      confirmVariant: 'primary' as const,
      icon: 'check',
      required: false,
      maxLength: 500,
      rows: 4,
    };
  });

  rejectDialogConfig = computed(() => {
    const approval = this.showRejectDialog().approval;
    const employeeName = approval?.contractEmployeeName || 'this contract';
    return {
      title: this.translationService.translate(
        'contractApprovals.dialog.rejectTitle'
      ),
      message: this.translationService.translate(
        'contractApprovals.dialog.rejectMessage',
        { name: employeeName }
      ),
      label: this.translationService.translate(
        'contractApprovals.dialog.rejectLabel'
      ),
      placeholder: this.translationService.translate(
        'contractApprovals.dialog.rejectPlaceholder'
      ),
      confirmText: this.translationService.translate(
        'contractApprovals.actions.reject'
      ),
      cancelText: this.translationService.translate('common.cancel'),
      confirmVariant: 'danger' as const,
      icon: 'close',
      required: true,
      maxLength: 500,
      rows: 4,
    };
  });

  onApprove(approval: ContractApproval): void {
    this.showApproveDialog.set({ approval });
  }

  onReject(approval: ContractApproval): void {
    this.showRejectDialog.set({ approval });
  }

  onApproveConfirm(comments: string): void {
    const approval = this.showApproveDialog().approval;
    if (!approval) return;

    this.loading$.next(true);
    this.showApproveDialog.set({ approval: null });

    const request: ApprovalActionRequest = {
      comments: comments || undefined,
    };

    this.contractApprovalService
      .approve(approval.id, request)
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          this.loading$.next(false);
          this.notificationService.error(
            'Approve Failed',
            error.message || 'Failed to approve contract',
            { duration: 5000, persistent: false, autoClose: true }
          );
          return of(null);
        })
      )
      .subscribe({
        next: success => {
          this.loading$.next(false);
          if (success) {
            // Reload approvals after successful approval
            this.loadApprovals();
            this.notificationService.success(
              'Approved',
              `Contract for ${approval.contractEmployeeName || 'this contract'} has been approved`,
              { duration: 3000, autoClose: true }
            );
          }
        },
      });
  }

  onRejectConfirm(reason: string): void {
    const approval = this.showRejectDialog().approval;
    if (!approval) return;

    if (!reason || !reason.trim()) {
      this.notificationService.error(
        'Rejection Reason Required',
        'Please provide a reason for rejection',
        { duration: 3000, autoClose: true }
      );
      return;
    }

    this.loading$.next(true);
    this.showRejectDialog.set({ approval: null });

    const request: RejectionActionRequest = {
      reason: reason.trim(),
    };

    this.contractApprovalService
      .reject(approval.id, request)
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          this.loading$.next(false);
          this.notificationService.error(
            'Reject Failed',
            error.message || 'Failed to reject contract',
            { duration: 5000, persistent: false, autoClose: true }
          );
          return of(null);
        })
      )
      .subscribe({
        next: success => {
          this.loading$.next(false);
          if (success) {
            // Reload approvals after successful rejection
            this.loadApprovals();
            this.notificationService.warning(
              'Rejected',
              `Contract for ${approval.contractEmployeeName || 'this contract'} has been rejected`,
              { duration: 3000, autoClose: true }
            );
          }
        },
      });
  }

  onApproveDialogClose(): void {
    this.showApproveDialog.set({ approval: null });
  }

  onRejectDialogClose(): void {
    this.showRejectDialog.set({ approval: null });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  onRowClick = (item: unknown) => this.onView(item as ContractApproval);
  onRetryLoad = () => this.loadApprovals();
  onApprovalUpdated = () => {
    this.loadApprovals();
    this.isDetailModalOpen = false;
    this.selectedApproval = null;
  };
  onCloseDetailModal = () => {
    this.isDetailModalOpen = false;
    this.selectedApproval = null;
  };
}
