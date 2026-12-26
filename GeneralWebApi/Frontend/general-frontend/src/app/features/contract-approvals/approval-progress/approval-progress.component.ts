// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/approval-progress/approval-progress.component.ts
import { Component, Input } from '@angular/core';
import { TranslatePipe } from '@core/pipes/translate.pipe';

/**
 * Finished steps of an approval, one segment per step: 1 of 2
 */
@Component({
  selector: 'app-approval-progress',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './approval-progress.component.html',
  styleUrls: ['./approval-progress.component.scss'],
})
export class ApprovalProgressComponent {
  @Input({ required: true }) done!: number;
  @Input({ required: true }) total!: number;

  get segments(): number[] {
    return Array.from({ length: this.total }, (_, index) => index + 1);
  }
}
