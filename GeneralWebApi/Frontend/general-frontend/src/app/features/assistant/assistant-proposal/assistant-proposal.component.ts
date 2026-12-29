// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-proposal/assistant-proposal.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { RouterLink } from '@angular/router';
import {
  BaseButtonComponent,
  BaseErrorComponent,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { ProposalState } from '../assistant-chat.service';
import { formatFullDay } from '../../leave/leave-period';

const LEAVE = {
  check: 'assistant.proposal.check',
  confirm: 'assistant.proposal.confirm',
  discarded: 'assistant.proposal.discarded',
  missing: 'assistant.proposal.noDays',
  done: 'leave.requested',
  open: 'assistant.data.open',
  link: '/private/leave',
};
const TASK: typeof LEAVE = {
  check: 'assistant.task.check',
  confirm: 'assistant.task.confirm',
  discarded: 'assistant.task.discarded',
  missing: 'assistant.task.noTitle',
  done: 'tasks.saved',
  open: 'assistant.task.open',
  link: '/private/tasks',
};

/**
 * Leave or a task that the assistant has prepared. A model has read it from the question
 * and can be wrong, so the days are shown in full and nothing is saved without a click.
 */
@Component({
  selector: 'app-assistant-proposal',
  standalone: true,
  imports: [
    NgTemplateOutlet,
    RouterLink,
    BaseButtonComponent,
    BaseErrorComponent,
  ],
  templateUrl: './assistant-proposal.component.html',
  styleUrl: './assistant-proposal.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantProposalComponent {
  private locale = inject(LocaleService);
  protected t = createTranslator();

  result = input.required<AssistantToolResult>();
  state = input<ProposalState>('open');
  error = input<string>();
  confirmed = output<void>();
  discarded = output<void>();

  /** The first and the last day, or only one */
  days = computed(() => {
    const proposal = this.result().proposal;
    if (!proposal) return [];
    return [...new Set([proposal.startDate, proposal.endDate])].map(day =>
      formatFullDay(day, this.locale)
    );
  });

  texts = computed(() => (this.result().tool === 'create_task' ? TASK : LEAVE));

  /** With the last day but not the first, only the first is asked for */
  missing = computed(() => {
    const last = this.result().to;
    return last
      ? this.t('assistant.proposal.noStart', {
          date: formatFullDay(last, this.locale),
        })
      : this.t(this.texts().missing);
  });

  due = computed(() => {
    const day = this.result().task?.dueDate;
    return day ? formatFullDay(day, this.locale) : null;
  });

  formatDays(days: number): string {
    return this.locale.formatNumber(days);
  }
}
