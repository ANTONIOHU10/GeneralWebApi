// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-proposal/assistant-proposal.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { BaseButtonComponent } from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { LeaveService } from '@core/services/leave.service';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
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
  private leaveService = inject(LeaveService);
  private locale = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  protected t = createTranslator();

  result = input.required<AssistantToolResult>();
  state = signal<'open' | 'sending' | 'requested' | 'discarded' | 'failed'>(
    'open'
  );
  error = signal('');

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

  confirm(): void {
    const proposal = this.result().proposal;
    if (!proposal || this.state() !== 'open') return;
    this.state.set('sending');
    this.leaveService
      .confirmProposal(proposal.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.state.set('requested'),
        // It can be used only once, so there is no second try
        error: (error: Error) => {
          this.error.set(error.message);
          this.state.set('failed');
        },
      });
  }
}
