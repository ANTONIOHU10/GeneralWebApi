// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/tasks/task-form/task-form.component.ts
import { Component, computed, input, output } from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import { Task } from 'app/contracts/tasks/task.model';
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
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData()"
      [loading]="loading()"
      (formSubmit)="onSubmit($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class TaskFormComponent {
  private t = createTranslator();

  task = input<Task | null>(null);
  loading = input(false);

  save = output<TaskFormValue>();
  cancelled = output<void>();

  formData = computed<FormValues>(() => {
    const task = this.task();
    return {
      title: task?.title ?? '',
      description: task?.description ?? '',
      status: task?.status ?? 'Pending',
      priority: task?.priority ?? 'Medium',
      dueDate: task?.dueDate?.slice(0, 10) ?? null,
    };
  });

  formConfig = computed<FormConfig>(() => ({
    sections: [
      {
        key: 'task',
        title: this.t('tasks.form.task'),
        description: this.t('tasks.form.taskDescription'),
        order: 0,
      },
      {
        key: 'planning',
        title: this.t('tasks.form.planning'),
        description: this.t('tasks.form.planningDescription'),
        order: 1,
      },
    ],
    fields: [
      {
        key: 'title',
        type: 'input',
        label: this.t('tasks.titleLabel'),
        required: true,
        maxLength: 200,
        section: 'task',
        colSpan: 2,
      },
      {
        key: 'description',
        type: 'textarea',
        label: this.t('tasks.descriptionLabel'),
        maxLength: 2000,
        rows: 4,
        section: 'task',
        colSpan: 2,
      },
      {
        key: 'priority',
        type: 'select',
        label: this.t('tasks.priority'),
        required: true,
        options: TASK_PRIORITIES.map(value => ({
          value,
          label: this.t(`tasks.priority${value}`),
        })),
        section: 'planning',
      },
      {
        key: 'status',
        type: 'select',
        label: this.t('tasks.status'),
        required: true,
        options: TASK_STATUSES.map(value => ({
          value,
          label: this.t(`tasks.status${value}`),
        })),
        section: 'planning',
      },
      {
        key: 'dueDate',
        type: 'datepicker',
        label: this.t('tasks.dueDateLabel'),
        section: 'planning',
      },
    ],
    submitButtonText: this.task()
      ? this.t('common.saveChanges')
      : this.t('tasks.newTask'),
  }));

  onSubmit(values: FormValues): void {
    this.save.emit({
      title: String(values['title']),
      description: String(values['description'] ?? '') || null,
      status: values['status'] as Task['status'],
      priority: values['priority'] as Task['priority'],
      dueDate: (values['dueDate'] as string) || null,
    });
  }
}
