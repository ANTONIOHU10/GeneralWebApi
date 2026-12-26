// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-templates/add-contract-template/add-contract-template.component.ts
import { Component, computed, inject, output } from '@angular/core';
import { BaseFormComponent, FormValues } from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { ContractTemplateService } from '@core/services/contract-template.service';
import {
  getTemplateForm,
  getTemplateValues,
  toTemplateRequest,
} from '../template-form';

@Component({
  selector: 'app-add-contract-template',
  standalone: true,
  imports: [BaseFormComponent],
  template: `
    <app-base-form
      [config]="formConfig()"
      [formData]="formData"
      [loading]="state.saving()"
      (formSubmit)="save($event)"
      (formCancel)="cancelled.emit()"
    ></app-base-form>
  `,
})
export class AddContractTemplateComponent {
  private templateService = inject(ContractTemplateService);
  private t = createTranslator();

  templateCreated = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  readonly formData = getTemplateValues();
  formConfig = computed(() => getTemplateForm(this.t));

  save(values: FormValues): void {
    const template = toTemplateRequest(values);
    this.state.save(
      this.templateService.createContractTemplate(template),
      template.name,
      () => this.templateCreated.emit()
    );
  }
}
