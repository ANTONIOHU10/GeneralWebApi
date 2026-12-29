// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-withdraw/assistant-withdraw.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  output,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { LeaveRequest } from 'app/contracts/leave/leave.model';
import {
  BaseButtonComponent,
  BaseErrorComponent,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { formatFullDay } from '../../leave/leave-period';
import { Card, withdrawalKey } from '../assistant-chat.service';
import { getDays } from '../assistant-view/tool-view';

/** The own leave that can be withdrawn: nothing happens before a click on the right one */
@Component({
  selector: 'app-assistant-withdraw',
  standalone: true,
  imports: [RouterLink, BaseButtonComponent, BaseErrorComponent],
  templateUrl: './assistant-withdraw.component.html',
  styleUrl: '../assistant-proposal/assistant-proposal.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantWithdrawComponent {
  private locale = inject(LocaleService);
  protected t = createTranslator();

  result = input.required<AssistantToolResult>();
  cards = input<Record<string, Card>>({});
  withdrawn = output<number>();

  /** The days that were understood, because the model can be wrong */
  days = computed(() => {
    const { from, to } = this.result();
    return from && to ? getDays(from, to, this.locale, this.t) : null;
  });

  getCard(id: number): Card {
    return this.cards()[withdrawalKey(id)] ?? { state: 'open' };
  }

  formatPeriod({ startDate, endDate, dayPart }: LeaveRequest): string {
    const days = [...new Set([startDate, endDate])]
      .map(day => formatFullDay(day, this.locale))
      .join(' – ');
    return dayPart ? `${days}, ${this.t('leave.dayParts.' + dayPart)}` : days;
  }
}
