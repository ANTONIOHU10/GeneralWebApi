// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/tasks/task-form/task-form.component.ts
import {
  Component,
  EventEmitter,
  Input,
  OnDestroy,
  OnInit,
  Output,
  inject,
} from '@angular/core';
import { Subject } from 'rxjs';
import { distinctUntilChanged, filter, takeUntil } from 'rxjs/operators';
import { Task } from 'app/contracts/tasks/task.model';
import { TranslationService } from '@core/services/translation.service';
import {
  BaseCardComponent,
  BaseFormComponent,
  FormConfig,
} from '../../../Shared/components/base';
import { TASK_PRIORITIES, TASK_STATUSES } from '../task-options';

export type TaskFormValue = Pick<
  Task,
  'title' | 'description' | 'status' | 'priority' | 'dueDate'
>;

/**
 * Form of a new or an existing task
 */
@Component({
  selector: 'app-task-form',
  standalone: true,
  imports: [BaseCardComponent, BaseFormComponent],
  templateUrl: './task-form.component.html',
})
export class TaskFormComponent implements OnInit, OnDestroy {
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  @Input() task: Task | null = null;
  @Input() loading = false;

  @Output() save = new EventEmitter<TaskFormValue>();
  @Output() cancelled = new EventEmitter<void>();

  formConfig: FormConfig = { sections: [], fields: [] };
  formData: Record<string, unknown> = {};

  ngOnInit(): void {
    this.formData = {
      title: this.task?.title ?? '',
      description: this.task?.description ?? '',
      status: this.task?.status ?? 'Pending',
      priority: this.task?.priority ?? 'Medium',
      dueDate: this.task?.dueDate?.slice(0, 10) ?? '',
    };

    // Wait for translations to load before initializing the form
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.initializeFormConfig());
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initializeFormConfig(): void {
    const t = (key: string) => this.translationService.translate(key);
    const section = '_main';
    this.formConfig = {
      sections: [{ key: section, title: '', description: '', order: 0 }],
      layout: {
        columns: 3,
        gap: '1.5rem',
        sectionGap: '2rem',
        labelPosition: 'top',
        showSectionDividers: false,
      },
      fields: [
        {
          key: 'title',
          type: 'input',
          label: t('tasks.titleLabel'),
          placeholder: t('tasks.titlePlaceholder'),
          required: true,
          maxLength: 200,
          section,
          order: 0,
          colSpan: 3,
        },
        {
          key: 'description',
          type: 'textarea',
          label: t('tasks.descriptionLabel'),
          placeholder: t('tasks.descriptionPlaceholder'),
          maxLength: 2000,
          rows: 4,
          section,
          order: 1,
          colSpan: 3,
        },
        {
          key: 'status',
          type: 'select',
          label: t('tasks.status'),
          required: true,
          options: TASK_STATUSES.map(value => ({
            value,
            label: t(`tasks.status${value}`),
          })),
          section,
          order: 2,
          colSpan: 1,
        },
        {
          key: 'priority',
          type: 'select',
          label: t('tasks.priority'),
          required: true,
          options: TASK_PRIORITIES.map(value => ({
            value,
            label: t(`tasks.priority${value}`),
          })),
          section,
          order: 3,
          colSpan: 1,
        },
        {
          key: 'dueDate',
          type: 'datepicker',
          label: t('tasks.dueDateLabel'),
          section,
          order: 4,
          colSpan: 1,
        },
      ],
      submitButtonText: t('common.save'),
      cancelButtonText: t('common.cancel'),
      submitButtonVariant: 'primary',
      cancelButtonVariant: 'secondary',
    };
  }

  onSubmit(data: Record<string, unknown>): void {
    const text = (key: string) => String(data[key] ?? '').trim();
    if (!text('title')) return;

    this.save.emit({
      title: text('title'),
      description: text('description') || null,
      status: data['status'] as Task['status'],
      priority: data['priority'] as Task['priority'],
      dueDate: text('dueDate') || null,
    });
  }
}
