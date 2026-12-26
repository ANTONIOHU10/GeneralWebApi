// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/contract-approval-detail/contract-approval-detail.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterModule } from '@angular/router';
import { Observable, Subject, Subscription } from 'rxjs';
import { distinctUntilChanged, filter, takeUntil } from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BaseTextareaComponent,
} from '../../../Shared/components/base';
import { NotificationService } from '../../../Shared/services';
import { ContractApprovalService } from '@core/services/contract-approval.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { asUtc } from '@core/utils/date.util';
import {
  ContractApproval,
  ContractApprovalStep,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { toApproval } from '../../approvals/approval';
import { ApprovalDueComponent } from '../../approvals/approval-due/approval-due.component';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import {
  getApprovalStatusLabelKey,
  getApprovalStatusVariant,
} from '../approval-status';

interface StepView {
  id: number;
  name: string;
  look: 'approved' | 'rejected' | 'current' | 'open';
  icon: string;
  text: string;
  comment: string | null;
}

const STEP_ICONS: Record<StepView['look'], string> = {
  approved: 'check',
  rejected: 'close',
  current: 'schedule',
  open: 'more_horiz',
};

@Component({
  selector: 'app-contract-approval-detail',
  standalone: true,
  imports: [
    FormsModule,
    RouterModule,
    ApprovalDueComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BaseTextareaComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-approval-detail.component.html',
  styleUrls: ['./contract-approval-detail.component.scss'],
})
export class ContractApprovalDetailComponent implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private notificationService = inject(NotificationService);
  private contractApprovalService = inject(ContractApprovalService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;
  private language = signal(''); // Texts and dates follow the language

  readonly commentId = 'approval-comment';
  readonly getStatusVariant = getApprovalStatusVariant;
  readonly getStatusLabelKey = getApprovalStatusLabelKey;
  readonly getTypeLabelKey = getContractTypeLabelKey;

  approval = signal<ContractApproval | null>(null);
  error = signal<string | null>(null);
  comment = signal('');
  commentError = signal('');
  submitting = signal<'approve' | 'reject' | null>(null);

  // Only set while the current step is late
  lateApproval = computed(() => {
    const approval = this.approval();
    const late = approval?.status === 'Pending' && toApproval(approval);
    return late && (late.daysLate ?? 0) > 0 ? late : null;
  });

  steps = computed<StepView[]>(() => {
    this.language();
    const approval = this.approval();
    return (approval?.approvalSteps ?? []).map(step => {
      const look = this.getStepLook(step, approval!);
      return {
        id: step.id,
        name: step.stepName,
        look,
        icon: STEP_ICONS[look],
        text: this.getStepText(step, look, approval!),
        comment: step.comments,
      };
    });
  });

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() =>
        this.language.set(this.localeService.getCurrentLanguage())
      );

    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(() => {
      this.approval.set(null);
      this.comment.set('');
      this.commentError.set('');
      this.load();
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  load(): void {
    this.error.set(null);
    this.loadRequest?.unsubscribe();
    this.loadRequest = this.contractApprovalService
      .getApprovalById(Number(this.route.snapshot.params['id']))
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: approval => this.approval.set(approval),
        error: error => {
          this.approval.set(null);
          this.error.set(error.message || 'Failed to load approval');
        },
      });
  }

  approve(approval: ContractApproval): void {
    this.submit(
      'approve',
      approval,
      this.contractApprovalService.approve(approval.id, {
        comments: this.comment().trim() || undefined,
      })
    );
  }

  reject(approval: ContractApproval): void {
    const reason = this.comment().trim();
    if (!reason) {
      this.commentError.set('contractApprovals.detail.reasonRequired');
      document.getElementById(this.commentId)?.focus();
      return;
    }
    this.submit(
      'reject',
      approval,
      this.contractApprovalService.reject(approval.id, { reason })
    );
  }

  onCommentChange(comment: string): void {
    this.comment.set(comment);
    this.commentError.set('');
  }

  private submit(
    action: 'approve' | 'reject',
    approval: ContractApproval,
    request: Observable<boolean>
  ): void {
    const text = (key: string) =>
      this.translationService.translate(
        `contractApprovals.detail.notifications.${action}${key}`,
        { name: this.getEmployeeName(approval) }
      );

    this.submitting.set(action);
    request.pipe(takeUntil(this.destroy$)).subscribe({
      next: () => {
        this.submitting.set(null);
        this.comment.set('');
        this.notificationService.success(
          text('Success'),
          text('SuccessMessage'),
          { duration: 3000, autoClose: true }
        );
        this.load();
      },
      error: error => {
        this.submitting.set(null);
        this.notificationService.error(
          text('Failed'),
          error.message || text('FailedMessage'),
          { duration: 5000, persistent: false, autoClose: true }
        );
      },
    });
  }

  getEmployeeName(approval: ContractApproval): string {
    return approval.contractEmployeeName || `#${approval.contractId}`;
  }

  formatDay(day?: string | null): string {
    return day ? this.localeService.formatDay(day) : '';
  }

  formatLongDay(time: string): string {
    return this.localeService.formatLongDay(asUtc(time));
  }

  private getStepLook(
    step: ContractApprovalStep,
    approval: ContractApproval
  ): StepView['look'] {
    if (step.status === 'Approved') return 'approved';
    if (step.status === 'Rejected') return 'rejected';
    return approval.status === 'Pending' &&
      step.stepOrder === approval.currentApprovalLevel
      ? 'current'
      : 'open';
  }

  private getStepText(
    step: ContractApprovalStep,
    look: StepView['look'],
    approval: ContractApproval
  ): string {
    const t = (key: string, params?: Record<string, string>) =>
      this.translationService.translate(
        `contractApprovals.detail.${key}`,
        params
      );

    if (look === 'approved' || look === 'rejected') {
      const name = step.processedByName || `#${step.processedBy}`;
      const text = t(look === 'approved' ? 'approvedBy' : 'rejectedBy', {
        name,
      });
      return step.processedAt
        ? `${text} · ${this.localeService.formatDateTime(asUtc(step.processedAt))}`
        : text;
    }

    // DepartmentManager -> Department Manager. Only admins may do steps of nobody.
    const approver =
      step.approverUserName ||
      step.approverRole.replace(/([a-z])([A-Z])/g, '$1 $2') ||
      'Admin';
    if (look === 'open') {
      return approval.status === 'Pending'
        ? t('next', { name: approver })
        : t('notNeeded');
    }

    const text = approval.canReject
      ? t('waitingForYou')
      : t('waitingFor', { name: approver });
    return step.dueDate
      ? `${text} · ${t('due', { date: this.formatLongDay(step.dueDate) })}`
      : text;
  }
}
