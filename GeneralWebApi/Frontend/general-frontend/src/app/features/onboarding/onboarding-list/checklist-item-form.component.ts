// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/onboarding/onboarding-list/checklist-item-form.component.ts
import { Component, computed, input, output } from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../../../Shared/components/base';
import { createTranslator } from '../../../Shared/utils/translator';
import {
  ChecklistResponsible,
  NewChecklistItem,
} from '@core/services/checklist.service';
import { getToday } from '../../contracts/contract-dates';

/**
 * Form of an item that is not in the template
 */
@Component({
  selector: 'app-checklist-item-form',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData"
      [loading]="loading()"
      (formSubmit)="onSubmit($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class ChecklistItemFormComponent {
  private t = createTranslator();

  employeeName = input('');
  loading = input(false);

  save = output<NewChecklistItem>();
  cancelled = output<void>();

  readonly formData: FormValues = {
    title: '',
    responsible: 'HR',
    dueDate: getToday(),
  };

  formConfig = computed<FormConfig>(() => ({
    sections: [
      {
        key: 'item',
        title: this.t('onboarding.addItem'),
        description: this.employeeName(),
        order: 0,
      },
    ],
    fields: [
      {
        key: 'title',
        type: 'input',
        label: this.t('onboarding.form.title'),
        required: true,
        maxLength: 200,
        section: 'item',
        colSpan: 2,
      },
      {
        key: 'responsible',
        type: 'select',
        label: this.t('onboarding.form.responsible'),
        required: true,
        options: ['HR', 'Manager'].map(value => ({
          value,
          label: this.t(`onboarding.responsibles.${value}`),
        })),
        section: 'item',
      },
      {
        key: 'dueDate',
        type: 'datepicker',
        label: this.t('onboarding.form.dueDate'),
        required: true,
        section: 'item',
      },
    ],
    submitButtonText: this.t('onboarding.addItem'),
  }));

  onSubmit(values: FormValues): void {
    this.save.emit({
      title: String(values['title']).trim(),
      responsible: values['responsible'] as ChecklistResponsible,
      dueDate: String(values['dueDate']),
    });
  }
}
