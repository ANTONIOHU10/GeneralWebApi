// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/approvals/approval-due/approval-due.component.ts
import { Component, inject, Input } from '@angular/core';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LocaleService } from '@core/services/locale.service';
import { Approval } from '../approval';

/**
 * When an approval is due: a date, today or the days it is late
 */
@Component({
  selector: 'app-approval-due',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './approval-due.component.html',
  styleUrls: ['./approval-due.component.scss'],
})
export class ApprovalDueComponent {
  private localeService = inject(LocaleService);

  @Input({ required: true }) approval!: Approval;

  get date(): string {
    return this.localeService.formatDay(this.approval.dueDate ?? '') || '—';
  }
}
