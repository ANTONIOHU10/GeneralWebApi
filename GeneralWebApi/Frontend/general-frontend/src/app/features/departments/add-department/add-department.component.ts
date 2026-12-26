// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/departments/add-department/add-department.component.ts
import { Component, computed, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../../../Shared/components/base';
import {
  FormOptionsService,
  OperationNotificationService,
} from '../../../Shared/services';
import { operationDone } from '../../../Shared/utils/operation-done';
import { createTranslator } from '../../../Shared/utils/translator';
import { DepartmentFacade } from '@store/department/department.facade';

@Component({
  selector: 'app-add-department',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData"
      [loading]="saving()"
      (formSubmit)="save($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class AddDepartmentComponent {
  private departmentFacade = inject(DepartmentFacade);
  private operationNotification = inject(OperationNotificationService);
  private formOptions = inject(FormOptionsService);
  private t = createTranslator();

  departmentCreated = output<void>();
  cancelled = output<void>();

  readonly formData: FormValues = {
    name: '',
    code: '',
    parentDepartmentId: null,
    description: '',
  };
  saving = signal(false);

  formConfig = computed<FormConfig>(() => {
    const section = 'department';
    const noParent = this.t('departments.detail.noParent');
    return {
      sections: [
        {
          key: section,
          title: this.t('departments.form.department'),
          description: this.t('departments.form.departmentDescription'),
        },
      ],
      fields: [
        {
          key: 'name',
          type: 'input',
          label: this.t('departments.columns.name'),
          required: true,
          maxLength: 100,
          section,
        },
        {
          key: 'code',
          type: 'input',
          label: this.t('departments.columns.code'),
          required: true,
          maxLength: 20,
          validator: value =>
            !value || /^[A-Z0-9_-]+$/.test(String(value).trim())
              ? null
              : this.t('departments.detail.errors.codeInvalid'),
          section,
        },
        {
          key: 'parentDepartmentId',
          type: 'select',
          label: this.t('departments.columns.parentDepartment'),
          options: [{ value: null, label: noParent }],
          loadOptions: this.formOptions.departments(noParent),
          section,
          colSpan: 2,
        },
        {
          key: 'description',
          type: 'textarea',
          label: this.t('common.description'),
          maxLength: 500,
          section,
          colSpan: 2,
        },
      ],
      submitButtonText: this.t('departments.tabs.add'),
    };
  });

  constructor() {
    operationDone(this.departmentFacade, 'create')
      .pipe(takeUntilDestroyed())
      .subscribe(error => {
        this.saving.set(false);
        if (error) this.departmentFacade.clearError();
        else this.departmentCreated.emit();
      });
  }

  save(values: FormValues): void {
    const name = String(values['name']);
    this.saving.set(true);
    this.operationNotification.trackOperation({
      type: 'create',
      employeeName: name,
    });
    this.departmentFacade.createDepartment({
      name,
      code: String(values['code']),
      description: String(values['description'] ?? ''),
      parentDepartmentId: values['parentDepartmentId'] as number | null,
      level: 1, // Level and path are set from the parent by the server
      path: '',
    });
  }
}
