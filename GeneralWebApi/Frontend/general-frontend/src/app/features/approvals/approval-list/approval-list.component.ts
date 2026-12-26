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
import { FormsModule } from '@angular/forms';
import { toObservable } from '@angular/core/rxjs-interop';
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
  BaseAvatarComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePromptDialogComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { LocalList } from '../../../Shared/utils/local-list';
import { getInitials } from '../../../Shared/utils/initials';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { TranslationService } from '@core/services/translation.service';
import { LocaleService } from '@core/services/locale.service';
import { NotificationService } from '../../../Shared/services';
import { ContractApprovalService } from '../../../core/services/contract-approval.service';
import {
  ContractApproval,
  ApprovalActionRequest,
  RejectionActionRequest,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { Router } from '@angular/router';
import { ApprovalProgressComponent } from '../../contract-approvals/approval-progress/approval-progress.component';
import { getFinishedSteps } from '../../contract-approvals/approval-status';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import { CONTRACT_TYPES } from 'app/contracts/contracts/contract.model';

interface Approval {
  id: number;
  contractId: number;
  employeeName: string;
  contractType?: string;
  stepName: string;
  finishedSteps: number;
  totalSteps: number;
  requestedAt: string;
  dueDate: string | null;
  daysLate: number | null; // Negative: days left
}

@Component({
  selector: 'app-approval-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseAvatarComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePromptDialogComponent,
    BaseSearchComponent,
    BaseSelectComponent,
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
  private localeService = inject(LocaleService);
  private router = inject(Router);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  // Everything that waits for the user is loaded at once
  contractType = signal('');
  list = new LocalList<Approval>(
    approval => approval.employeeName,
    approval =>
      !this.contractType() || approval.contractType === this.contractType()
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  readonly getTypeLabelKey = getContractTypeLabelKey;
  readonly getInitials = getInitials;

  searchConfig: SearchConfig = {};
  typeOptions: SelectOption[] = [];

  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  tableColumns: TableColumn[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false, // The buttons are in a column
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };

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
        this.initializeTable();
      });

    this.loadApprovals();
  }

  /**
   * Initialize the search and filter with translations
   */
  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.searchConfig = {
      placeholder: t('approvals.searchPlaceholder'),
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
  }

  onTypeFilterChange(contractType: string): void {
    this.contractType.set(contractType);
    this.list.goToPage(1);
  }

  /**
   * Initialize table columns with translations
   */
  private initializeTable(): void {
    this.tableColumns = [
      {
        key: 'employeeName',
        label: this.translationService.translate('approvals.columns.employee'),
        width: '27%',
        type: 'custom',
        templateKey: 'name', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'stepName',
        label: this.translationService.translate('approvals.columns.step'),
        width: '19%',
        type: 'text',
        sortable: true,
      },
      {
        key: 'finishedSteps',
        label: this.translationService.translate('approvals.columns.progress'),
        width: '14%',
        type: 'custom',
        templateKey: 'progress', // Matches ContentChild reference name
        sortable: false,
      },
      {
        key: 'requestedAt',
        label: this.translationService.translate(
          'approvals.columns.requestedAt'
        ),
        width: '11%',
        type: 'date',
        sortable: true,
      },
      {
        key: 'dueDate',
        label: this.translationService.translate('approvals.columns.dueDate'),
        width: '11%',
        type: 'custom',
        templateKey: 'date', // Matches ContentChild reference name
        sortable: true,
      },
      {
        key: 'actions',
        label: '',
        width: '18%',
        align: 'right',
        type: 'custom',
        templateKey: 'actions',
      },
    ];
  }

  /**
   * Transform ContractApproval to Approval format
   */
  private transformContractApproval(
    contractApproval: ContractApproval
  ): Approval {
    const currentStep = contractApproval.approvalSteps.find(
      step =>
        step.status === 'Pending' &&
        step.stepOrder === contractApproval.currentApprovalLevel
    );
    const dueDate = currentStep?.dueDate || null;

    return {
      id: contractApproval.id,
      contractId: contractApproval.contractId,
      employeeName:
        contractApproval.contractEmployeeName ||
        `#${contractApproval.contractId}`,
      contractType: contractApproval.contractType,
      stepName: currentStep?.stepName || currentStep?.approverRole || '',
      finishedSteps: getFinishedSteps(contractApproval),
      totalSteps: contractApproval.maxApprovalLevel,
      requestedAt: contractApproval.requestedAt,
      dueDate,
      daysLate: dueDate ? this.getDaysLate(dueDate) : null,
    };
  }

  // Calendar days between the due date and today
  private getDaysLate(dueDate: string): number {
    const day = (date: Date) =>
      Date.UTC(date.getFullYear(), date.getMonth(), date.getDate());
    return (day(new Date()) - day(new Date(dueDate))) / (1000 * 60 * 60 * 24);
  }

  getDueText({ dueDate, daysLate }: Approval): string {
    if (!dueDate || daysLate === null) return '—';
    if (daysLate < 0) return this.localeService.formatDay(dueDate);
    if (daysLate === 0) {
      return this.translationService.translate('approvals.due.today');
    }
    return this.translationService.translate(
      daysLate === 1 ? 'approvals.due.oneDayLate' : 'approvals.due.daysLate',
      { count: daysLate }
    );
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
        pageNumber: 1,
        pageSize: 1000,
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
          this.list.all.set(
            (response?.data ?? []).map(approval =>
              this.transformContractApproval(approval)
            )
          );
          this.loading$.next(false);
        },
      });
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
