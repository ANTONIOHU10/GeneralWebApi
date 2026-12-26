// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/approvals/approval-list/approval-list.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  computed,
} from '@angular/core';
import { CommonModule } from '@angular/common';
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
  BaseBadgeComponent,
  BasePaginationComponent,
  BasePromptDialogComponent,
  PaginationConfig,
  TableColumn,
  TableAction,
  TableConfig,
  BadgeVariant,
} from '../../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { NotificationService } from '../../../Shared/services';
import { ContractApprovalService } from '../../../core/services/contract-approval.service';
import {
  ContractApproval,
  ApprovalActionRequest,
  RejectionActionRequest,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { Router } from '@angular/router';
import { ApprovalProgressComponent } from '../../contract-approvals/approval-progress/approval-progress.component';
import { getContractTypeLabelKey } from '../../contracts/contract-status';

interface Approval {
  id: number;
  contractId: number;
  employeeName: string;
  contractType?: string;
  priority: 'low' | 'medium' | 'high' | 'urgent';
  requestedAt: string;
  dueDate: string | null;
  currentStep: number;
  totalSteps: number;
  approver: string | null;
}

@Component({
  selector: 'app-approval-list',
  standalone: true,
  imports: [
    CommonModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseBadgeComponent,
    BasePaginationComponent,
    BasePromptDialogComponent,
    ApprovalProgressComponent,
    TranslatePipe,
  ],
  templateUrl: './approval-list.component.html',
  styleUrls: ['./approval-list.component.scss'],
})
export class ApprovalListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private contractApprovalService = inject(ContractApprovalService);
  private translationService = inject(TranslationService);
  private router = inject(Router);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  approvals$ = new BehaviorSubject<Approval[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  readonly getTypeLabelKey = getContractTypeLabelKey;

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

  ngOnInit(): void {
    // Wait for translations to load before initializing table
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.initializeTable();
      });

    this.loadApprovals();
  }

  /**
   * Initialize table columns and actions with translations
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'employeeName',
        label: this.translationService.translate('approvals.columns.title'),
        width: '28%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
      },
      {
        key: 'currentStep',
        label: this.translationService.translate('approvals.columns.progress'),
        width: '16%',
        type: 'custom',
        templateKey: 'progress',
      },
      {
        key: 'approver',
        label: this.translationService.translate('approvals.columns.approver'),
        width: '18%',
        type: 'text',
      },
      {
        key: 'priority',
        label: this.translationService.translate('approvals.columns.priority'),
        width: '12%',
        type: 'custom',
        templateKey: 'priority',
      },
      {
        key: 'requestedAt',
        label: this.translationService.translate(
          'approvals.columns.requestedAt'
        ),
        width: '13%',
        type: 'date',
      },
      {
        key: 'dueDate',
        label: this.translationService.translate('approvals.columns.dueDate'),
        width: '13%',
        type: 'date',
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('approvals.actions.view'),
        icon: 'visibility',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onView(item as Approval),
      },
      {
        label: this.translationService.translate('approvals.actions.approve'),
        icon: 'check',
        variant: 'primary',
        showLabel: false,
        onClick: item => this.onApprove(item as Approval),
      },
      {
        label: this.translationService.translate('approvals.actions.reject'),
        icon: 'close',
        variant: 'danger',
        showLabel: false,
        onClick: item => this.onReject(item as Approval),
      },
    ];
  }

  /**
   * Transform ContractApproval to Approval format
   */
  private transformContractApproval(
    contractApproval: ContractApproval
  ): Approval {
    // Get the current step's approver from approvalSteps
    const currentStep = contractApproval.approvalSteps.find(
      step =>
        step.status === 'Pending' &&
        step.stepOrder === contractApproval.currentApprovalLevel
    );
    const approver =
      currentStep?.approverUserName || currentStep?.approverRole || null;

    // Get due date from current step
    const dueDate = currentStep?.dueDate || null;

    // Determine priority based on due date (if available)
    let priority: Approval['priority'] = 'medium';
    if (dueDate) {
      const daysUntilDue = Math.ceil(
        (new Date(dueDate).getTime() - new Date().getTime()) /
          (1000 * 60 * 60 * 24)
      );
      if (daysUntilDue < 1) priority = 'urgent';
      else if (daysUntilDue < 3) priority = 'high';
      else if (daysUntilDue < 7) priority = 'medium';
      else priority = 'low';
    }

    return {
      id: contractApproval.id,
      contractId: contractApproval.contractId,
      employeeName:
        contractApproval.contractEmployeeName ||
        `#${contractApproval.contractId}`,
      contractType: contractApproval.contractType,
      priority,
      requestedAt: contractApproval.requestedAt,
      dueDate,
      currentStep: contractApproval.currentApprovalLevel,
      totalSteps: contractApproval.maxApprovalLevel,
      approver,
    };
  }

  /**
   * Load the approvals that are waiting for the current user
   */
  loadApprovals(): void {
    this.loading$.next(true);
    this.error$.next(null);

    this.loadRequest?.unsubscribe();
    this.loadRequest = this.contractApprovalService
      .getPendingApprovals({
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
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
            this.approvals$.next(
              response.data.map(approval =>
                this.transformContractApproval(approval)
              )
            );
          } else {
            this.approvals$.next([]);
          }
          this.loading$.next(false);
        },
      });
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.loadApprovals();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.currentPage.set(1);
    this.loadApprovals();
  }

  getPriorityVariant(priority: Approval['priority']): BadgeVariant {
    return priority === 'urgent'
      ? 'danger'
      : priority === 'high'
        ? 'warning'
        : priority === 'medium'
          ? 'info'
          : 'secondary';
  }

  onView(approval: Approval): void {
    // Navigate to approval detail page with ID
    this.router.navigate(['/private/approvals', approval.id]);
  }

  showApproveDialog = signal<{ approval: Approval | null }>({ approval: null });
  showRejectDialog = signal<{ approval: Approval | null }>({ approval: null });

  // Computed dialog configs
  approveDialogConfig = computed(() => {
    this.showApproveDialog(); // Recompute on open, so the texts use the current language
    return {
      title: this.translationService.translate('approvals.dialog.approveTitle'),
      message: this.translationService.translate(
        'approvals.dialog.approveMessage'
      ),
      label: this.translationService.translate('common.description'),
      placeholder: this.translationService.translate(
        'approvals.dialog.approvePlaceholder'
      ),
      confirmText: this.translationService.translate(
        'approvals.actions.approve'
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
    this.showRejectDialog(); // Recompute on open, so the texts use the current language
    return {
      title: this.translationService.translate('approvals.dialog.rejectTitle'),
      message: this.translationService.translate(
        'approvals.dialog.rejectMessage'
      ),
      label: this.translationService.translate('common.description'),
      placeholder: this.translationService.translate(
        'approvals.dialog.rejectPlaceholder'
      ),
      confirmText: this.translationService.translate(
        'approvals.actions.reject'
      ),
      cancelText: this.translationService.translate('common.cancel'),
      confirmVariant: 'danger' as const,
      icon: 'close',
      required: true,
      maxLength: 500,
      rows: 4,
    };
  });

  onApprove(approval: Approval): void {
    this.showApproveDialog.set({ approval });
  }

  onApproveConfirm(comments?: string): void {
    const approval = this.showApproveDialog().approval;
    if (!approval) return;

    const request: ApprovalActionRequest = {
      comments: comments?.trim() || undefined,
    };

    this.loading$.next(true);
    this.showApproveDialog.set({ approval: null });

    this.contractApprovalService
      .approve(approval.id, request)
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          this.loading$.next(false);
          this.notificationService.error(
            'Approval Failed',
            error.message || 'Failed to approve the request',
            { duration: 5000 }
          );
          return of(false);
        })
      )
      .subscribe({
        next: success => {
          this.loading$.next(false);
          if (success) {
            this.notificationService.success(
              'Approved',
              `Contract for ${approval.employeeName} has been approved`,
              { duration: 3000 }
            );
            // Reload approvals to get updated status
            this.loadApprovals();
          }
        },
      });
  }

  onApproveDialogClose(): void {
    this.showApproveDialog.set({ approval: null });
  }

  onReject(approval: Approval): void {
    this.showRejectDialog.set({ approval });
  }

  onRejectConfirm(reason: string): void {
    const approval = this.showRejectDialog().approval;
    if (!approval) return;

    if (!reason || !reason.trim()) {
      this.notificationService.error(
        'Rejection Reason Required',
        'Please provide a reason for rejection',
        { duration: 3000 }
      );
      return;
    }

    const request: RejectionActionRequest = {
      reason: reason.trim(),
    };

    this.loading$.next(true);
    this.showRejectDialog.set({ approval: null });

    this.contractApprovalService
      .reject(approval.id, request)
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          this.loading$.next(false);
          this.notificationService.error(
            'Rejection Failed',
            error.message || 'Failed to reject the request',
            { duration: 5000 }
          );
          return of(false);
        })
      )
      .subscribe({
        next: success => {
          this.loading$.next(false);
          if (success) {
            this.notificationService.warning(
              'Rejected',
              `Contract for ${approval.employeeName} has been rejected`,
              { duration: 3000 }
            );
            // Reload approvals to get updated status
            this.loadApprovals();
          }
        },
      });
  }

  onRejectDialogClose(): void {
    this.showRejectDialog.set({ approval: null });
  }

  onRowClick = (item: unknown) => this.onView(item as Approval);
  onRetryLoad = () => this.loadApprovals();

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
