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
import { ContractApproval } from 'app/contracts/contract-approvals/contract-approval.model';
import { toApproval } from '../../approvals/approval';
import { ApprovalDueComponent } from '../../approvals/approval-due/approval-due.component';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import { ApprovalTimelineComponent } from '../approval-timeline/approval-timeline.component';
import {
  getApprovalStatusLabelKey,
  getApprovalStatusVariant,
} from '../approval-status';

@Component({
  selector: 'app-contract-approval-detail',
  standalone: true,
  imports: [
    FormsModule,
    RouterModule,
    ApprovalDueComponent,
    ApprovalTimelineComponent,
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
}
