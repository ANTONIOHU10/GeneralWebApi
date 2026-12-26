// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-approvals/approval-progress/approval-progress.component.ts
import { Component, Input } from '@angular/core';

/**
 * Current step of an approval as a small bar, for example 1/2
 */
@Component({
  selector: 'app-approval-progress',
  standalone: true,
  templateUrl: './approval-progress.component.html',
  styleUrls: ['./approval-progress.component.scss'],
})
export class ApprovalProgressComponent {
  @Input({ required: true }) step!: number;
  @Input({ required: true }) total!: number;

  get percent(): number {
    return this.total ? Math.round((this.step / this.total) * 100) : 0;
  }
}
