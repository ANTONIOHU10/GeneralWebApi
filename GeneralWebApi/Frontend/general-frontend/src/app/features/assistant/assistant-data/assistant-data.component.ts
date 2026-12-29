// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-data/assistant-data.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { BaseBadgeComponent } from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { LeaveRequest } from 'app/contracts/leave/leave.model';
import { formatPeriod } from '../../leave/leave-period';
import { STATUS_VARIANTS } from '../../leave/leave-status';

/** What a tool found for the person who asks: straight from the system, not written by a model */
@Component({
  selector: 'app-assistant-data',
  standalone: true,
  imports: [RouterLink, BaseBadgeComponent],
  templateUrl: './assistant-data.component.html',
  styleUrl: './assistant-data.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantDataComponent {
  private locale = inject(LocaleService);
  protected t = createTranslator();
  readonly variants = STATUS_VARIANTS;

  result = input.required<AssistantToolResult>();

  /** What the list shows, because the model can have understood something else */
  filters = computed(() => {
    const { status, type, year } = this.result();
    const names = [
      type && this.t('leave.types.' + type),
      status && this.t('leave.statuses.' + status),
      year && String(year),
    ].filter(Boolean);
    return names.length ? names.join(' · ') : this.t('assistant.data.all');
  });

  formatDays(days: number): string {
    return this.locale.formatNumber(days);
  }

  formatPeriod(request: LeaveRequest): string {
    return formatPeriod(request, this.locale, this.t);
  }
}
