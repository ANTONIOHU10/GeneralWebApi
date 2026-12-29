// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-proposal/assistant-proposal.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { BaseButtonComponent } from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { ProposalState } from '../assistant-chat.service';
import { formatFullDay } from '../../leave/leave-period';

/**
 * Leave that the assistant has prepared. A model has read the days from the question
 * and can be wrong, so they are shown in full and nothing is requested without a click.
 */
@Component({
  selector: 'app-assistant-proposal',
  standalone: true,
  imports: [RouterLink, BaseButtonComponent],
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

  formatDays(days: number): string {
    return this.locale.formatNumber(days);
  }
}
