// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/assistant/assistant-view/assistant-view.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { LocaleService } from '@core/services/locale.service';
import { AssistantToolResult } from 'app/contracts/assistant/assistant.model';
import { createTranslator } from '../../../Shared/utils/translator';
import { getToolView } from './tool-view';

/** Figures and a list that a tool found: straight from the system, not written by a model */
@Component({
  selector: 'app-assistant-view',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './assistant-view.component.html',
  styleUrl: './assistant-view.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantViewComponent {
  private locale = inject(LocaleService);
  protected t = createTranslator();

  result = input.required<AssistantToolResult>();
  view = computed(() => getToolView(this.result(), this.t, this.locale));
}
