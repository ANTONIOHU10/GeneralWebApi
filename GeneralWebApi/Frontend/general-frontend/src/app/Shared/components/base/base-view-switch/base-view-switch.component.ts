// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/base/base-view-switch/base-view-switch.component.ts
import { Component, model } from '@angular/core';
import { TranslatePipe } from '@core/pipes/translate.pipe';

/**
 * Table / Cards switch of the list pages: <app-base-view-switch [(view)]="viewMode">
 */
@Component({
  selector: 'app-base-view-switch',
  standalone: true,
  imports: [TranslatePipe],
  templateUrl: './base-view-switch.component.html',
  styleUrls: ['./base-view-switch.component.scss'],
})
export class BaseViewSwitchComponent {
  view = model.required<'table' | 'card'>();
}
