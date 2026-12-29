// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/base/base-error/base-error.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  booleanAttribute,
  input,
  output,
} from '@angular/core';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { BaseButtonComponent } from '../base-button/base-button.component';

/**
 * Something that could not be loaded or done. In the middle of the place that stays empty,
 * or on one line (`inline`) beside what failed, such as a message of a chat.
 */
@Component({
  selector: 'app-base-error',
  standalone: true,
  imports: [BaseButtonComponent, TranslatePipe],
  templateUrl: './base-error.component.html',
  styleUrl: './base-error.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BaseErrorComponent {
  message = input.required<string>();
  inline = input(false, { transform: booleanAttribute });
  showRetry = input(true);

  retry = output<void>();
}
