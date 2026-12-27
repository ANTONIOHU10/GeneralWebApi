// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employee-documents/document-form/document-form.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import { BaseFormComponent, FormValues } from '../../../Shared/components/base';
import { FormOptionsService } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { EmployeeDocumentService } from '@core/services/employee-document.service';
import {
  getDocumentForm,
  getDocumentValues,
  toDocumentRequest,
} from '../document-fields';
import { DocumentKind } from '../document-kinds';

/**
 * Form to add a document of an employee
 */
@Component({
  selector: 'app-document-form',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData()"
      [loading]="state.saving()"
      (formSubmit)="save($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class DocumentFormComponent {
  private documentService = inject(EmployeeDocumentService);
  private employees = inject(FormOptionsService).employees();
  private t = createTranslator();

  kind = input.required<DocumentKind>();
  created = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  formData = computed(() => getDocumentValues(this.kind()));
  formConfig = computed(() =>
    getDocumentForm(this.kind(), this.t, this.employees)
  );

  save(values: FormValues): void {
    const { endpoint, key } = this.kind();
    this.state.save(
      this.documentService.create(
        endpoint,
        toDocumentRequest(this.kind(), values)
      ),
      this.t(`employeeDocuments.${key}.title`),
      () => this.created.emit()
    );
  }
}
