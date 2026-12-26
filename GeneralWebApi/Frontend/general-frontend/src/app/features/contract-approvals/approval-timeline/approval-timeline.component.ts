// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/approval-timeline/approval-timeline.component.ts
import { Component, computed, inject, input } from '@angular/core';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import {
  ContractApproval,
  ContractApprovalStep,
} from 'app/contracts/contract-approvals/contract-approval.model';
import { createTranslator } from '../../../Shared/utils/translator';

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

/**
 * The steps of an approval: who approved, and who is next
 */
@Component({
  selector: 'app-approval-timeline',
  standalone: true,
  templateUrl: './approval-timeline.component.html',
  styleUrls: ['./approval-timeline.component.scss'],
})
export class ApprovalTimelineComponent {
  private localeService = inject(LocaleService);
  private t = createTranslator();

  approval = input.required<ContractApproval>();

  steps = computed<StepView[]>(() => {
    const approval = this.approval();
    return approval.approvalSteps.map(step => {
      const look = this.getStepLook(step, approval);
      return {
        id: step.id,
        name: step.stepName,
        look,
        icon: STEP_ICONS[look],
        text: this.getStepText(step, look, approval),
        comment: step.comments,
      };
    });
  });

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
      this.t(`contractApprovals.detail.${key}`, params);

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
      ? `${text} · ${t('due', { date: this.localeService.formatLongDay(asUtc(step.dueDate)) })}`
      : text;
  }
}
