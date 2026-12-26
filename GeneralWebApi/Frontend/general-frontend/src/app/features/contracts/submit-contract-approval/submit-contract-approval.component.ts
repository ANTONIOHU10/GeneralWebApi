// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/submit-contract-approval/submit-contract-approval.component.ts
import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { map } from 'rxjs/operators';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
  SelectOption,
} from '../../../Shared/components/base';
import { FormOptionsService } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { ContractApprovalService } from '@core/services/contract-approval.service';
import { ContractService } from '@core/services/contract.service';
import { Contract } from 'app/contracts/contracts/contract.model';
import {
  getApprovalFields,
  getApprovalSteps,
  toApprovalSteps,
} from '../approval-fields';
import { getContractTypeLabelKey } from '../contract-status';

/**
 * Form to submit a contract that exists for approval
 */
@Component({
  selector: 'app-submit-contract-approval',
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
export class SubmitContractApprovalComponent {
  private contractService = inject(ContractService);
  private approvalService = inject(ContractApprovalService);
  private formOptions = inject(FormOptionsService);
  private t = createTranslator();

  /** Contract that is already chosen */
  contractId = input<number | null>(null);

  /** Id of the contract */
  approvalSubmitted = output<number>();
  cancelled = output<void>();

  readonly state = new SaveState();
  private contract = signal<Contract | null>(null);

  formData = computed<FormValues>(() => ({
    contractId: this.contractId(),
    flow: 'standard',
  }));

  formConfig = computed<FormConfig>(() => {
    const text = (key: string) => this.t(`contracts.form.${key}`);
    const contract = this.contract();
    return {
      sections: [
        {
          key: 'contract',
          title: this.t('contracts.submitApproval.contract'),
          description: this.t('contracts.submitApproval.contractDescription'),
          order: 0,
        },
        {
          key: 'approval',
          title: text('approval'),
          description: text('approvalDescription'),
          order: 1,
        },
      ],
      fields: [
        {
          key: 'contractId',
          type: 'select',
          label: this.t('contracts.submitApproval.contract'),
          required: true,
          showAsCard: true,
          options: contract ? [this.toOption(contract)] : [],
          loadOptions: searchTerm =>
            this.contractService
              .getContracts({ searchTerm, pageNumber: 1, pageSize: 100 })
              .pipe(
                map(({ data }) =>
                  (data ?? []).map(found => this.toOption(found))
                )
              ),
          section: 'contract',
          colSpan: 2,
        },
        ...getApprovalFields(
          this.t,
          this.formOptions,
          ['standard', 'custom'],
          'approval'
        ),
      ],
      summary: {
        title: text('summary'),
        items: [{ key: 'contractId' }],
        steps: {
          title: text('next'),
          items: values => getApprovalSteps(this.t, values),
        },
      },
      submitButtonText: this.t('contracts.tabs.submitApproval'),
    };
  });

  constructor() {
    effect(onCleanup => {
      const id = this.contractId();
      if (!id) return;
      const request = this.contractService
        .getContractById(String(id))
        .subscribe({
          next: contract => this.contract.set(contract),
          error: () => this.contract.set(null),
        });
      onCleanup(() => request.unsubscribe());
    });
  }

  save(values: FormValues): void {
    const contractId = Number(values['contractId']);
    this.state.save(
      this.approvalService.submitForApproval(contractId, {
        comments: (values['comments'] as string) || undefined,
        ApprovalSteps: toApprovalSteps(this.t, this.formOptions, values),
      }),
      this.t('contracts.number', { id: contractId }),
      () => this.approvalSubmitted.emit(contractId)
    );
  }

  private toOption(contract: Contract): SelectOption {
    return {
      value: Number(contract.id),
      label: contract.employeeName || `#${contract.id}`,
      description: [
        this.t(getContractTypeLabelKey(contract.contractType)),
        `#${contract.id}`,
      ].join(' · '),
    };
  }
}
