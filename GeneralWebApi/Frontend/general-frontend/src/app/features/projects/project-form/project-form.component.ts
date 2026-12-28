// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/projects/project-form/project-form.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  BaseButtonComponent,
  BaseDatepickerComponent,
  BaseInputComponent,
} from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { ProjectService } from '@core/services/project.service';
import { ProjectDetail } from 'app/contracts/projects/project.model';
import {
  ProjectDraft,
  checkProject,
  toDraft,
  toProject,
} from '../project-values';

/**
 * Creates or changes a project
 */
@Component({
  selector: 'app-project-form',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseDatepickerComponent,
    BaseInputComponent,
  ],
  templateUrl: './project-form.component.html',
  styleUrl: './project-form.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProjectFormComponent {
  private projectService = inject(ProjectService);
  protected t = createTranslator();

  /** Nothing for a new one */
  readonly project = input<ProjectDetail | null>(null);
  readonly saved = output<number>();
  readonly closed = output<void>();

  readonly state = new SaveState();
  readonly draft = linkedSignal(() => toDraft(this.project()));
  /** Errors are shown after the first attempt to save */
  private submitted = signal(false);
  private problems = computed(() =>
    checkProject(this.draft(), this.project()?.assignments)
  );
  errors = computed(() =>
    this.submitted()
      ? Object.fromEntries(
          Object.entries(this.problems()).map(([k, key]) => [k, this.t(key)])
        )
      : {}
  );

  change(values: Partial<ProjectDraft>): void {
    this.draft.update(draft => ({ ...draft, ...values }));
  }

  submit(): void {
    this.submitted.set(true);
    if (Object.keys(this.problems()).length) return;
    const project = toProject(this.draft(), this.project()?.version);
    this.state.save(
      this.projectService.save(this.project()?.id ?? null, project),
      project.name,
      ({ id }) => this.saved.emit(id)
    );
  }
}
