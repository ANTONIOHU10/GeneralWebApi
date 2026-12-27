// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contracts/contract-form/contract-form.component.ts
import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormField,
  FormValues,
  SelectOption,
} from '../../../Shared/components/base';
import { FormOptionsService, toEmployeeOption } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { ContractService } from '@core/services/contract.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import {
  CONTRACT_STATUSES,
  CONTRACT_TYPES,
  Contract,
} from 'app/contracts/contracts/contract.model';
import {
  getApprovalFields,
  getApprovalSteps,
  toApprovalSteps,
} from '../approval-fields';
import {
  addDays,
  addMonths,
  getDaysBetween,
  getToday,
} from '../contract-dates';
import {
  getContractStatusLabelKey,
  getContractTypeLabelKey,
} from '../contract-status';

const TYPES_WITH_END = ['Fixed', 'Temporary', 'Internship'];
const REMINDER_DAYS = [30, 60, 90];

/**
 * Form to add a contract, or to edit the given one
 */
@Component({
  selector: 'app-contract-form',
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
export class ContractFormComponent {
  private contractService = inject(ContractService);
  private employeeService = inject(EmployeeService);
  private formOptions = inject(FormOptionsService);
  private localeService = inject(LocaleService);
  private t = createTranslator();

  // Same rule as the API: without an approval, only an admin makes a contract active
  private isAdmin = inject(AuthService).getRolesFromToken().includes('Admin');

  contract = input<Contract | null>(null);
  /** Employee of a new contract */
  employeeId = input<number | null>(null);

  saved = output<Contract>();
  cancelled = output<void>();

  readonly state = new SaveState();
  private employee = signal<SelectOption | null>(null);

  formData = computed<FormValues>(() => {
    const contract = this.contract();
    if (!contract) {
      return {
        employeeId: this.employeeId(),
        contractType: 'Indefinite',
        startDate: getToday(),
        endDate: null,
        reminderDays: 30,
        salary: null,
        notes: '',
        flow: 'standard',
      };
    }
    return {
      employeeId: contract.employeeId,
      contractType: contract.contractType,
      status: contract.status,
      startDate: toDay(contract.startDate),
      endDate: toDay(contract.endDate),
      reminderDays: this.getReminderDays(contract),
      salary: contract.salary ?? null,
      notes: contract.notes,
    };
  });

  formConfig = computed<FormConfig>(() => {
    const contract = this.contract();
    const text = (key: string) => this.t(`contracts.form.${key}`);

    return {
      sections: [
        {
          key: 'employee',
          title: this.t('contracts.columns.employee'),
          description: contract ? '' : text('employeeDescription'),
          order: 0,
        },
        {
          key: 'terms',
          title: text('terms'),
          description: text(
            contract?.status === 'Active' && !this.isAdmin
              ? 'termsNeedApproval'
              : 'termsDescription'
          ),
          order: 1,
        },
        {
          key: 'approval',
          title: text('approval'),
          description: text('approvalDescription'),
          order: 2,
        },
      ],
      fields: [
        this.getEmployeeField(),
        ...this.getTermsFields(contract),
        ...(contract
          ? []
          : getApprovalFields(
              this.t,
              this.formOptions,
              [
                'standard',
                'custom',
                ...(this.isAdmin ? ['none' as const] : []),
              ],
              'approval'
            )),
      ],
      summary: {
        title: text('summary'),
        items: [
          { key: 'employeeId' },
          { key: 'contractType', label: this.t('common.type') },
          { key: 'startDate' },
          {
            key: 'endDate',
            format: value =>
              value
                ? this.localeService.formatDay(String(value))
                : this.t('contracts.noEndDate'),
          },
          { key: 'salary' },
        ],
        steps: contract
          ? undefined
          : {
              title: text('next'),
              items: values => getApprovalSteps(this.t, values),
            },
      },
      submitButtonText: contract
        ? this.t('common.saveChanges')
        : ({ flow }) =>
            this.t(
              flow === 'none'
                ? 'contracts.tabs.add'
                : 'contracts.tabs.submitApproval'
            ),
    };
  });

  constructor() {
    // The card of the employee shows more than the contract knows
    effect(onCleanup => {
      const id = this.contract()?.employeeId ?? this.employeeId();
      if (!id) return;
      const request = this.employeeService
        .getEmployeeById(String(id))
        .subscribe({
          next: employee => this.employee.set(toEmployeeOption(employee)),
          error: () => this.employee.set({ value: id, label: `#${id}` }),
        });
      onCleanup(() => request.unsubscribe());
    });
  }

  save(values: FormValues): void {
    const contract = this.contract();
    const endDate = values['endDate'] as string | null;
    const terms = {
      EmployeeId: Number(values['employeeId']),
      ContractType: String(values['contractType']),
      StartDate: String(values['startDate']),
      EndDate: endDate || null,
      Salary: values['salary'] as number | null,
      Notes: String(values['notes'] ?? ''),
      RenewalReminderDate: this.getReminderDate(values),
    };

    this.state.save(
      contract
        ? this.contractService.updateContract({
            ...terms,
            Id: Number(contract.id),
            Status: String(values['status']),
          })
        : this.contractService.createContract({
            ...terms,
            Status: values['flow'] === 'none' ? 'Active' : 'Pending',
            SubmitForApproval: values['flow'] !== 'none',
            ApprovalComments: (values['comments'] as string) || null,
            ApprovalSteps: toApprovalSteps(this.t, this.formOptions, values),
          }),
      this.t('contracts.detail.heading', {
        type: this.t(getContractTypeLabelKey(terms.ContractType)),
      }),
      saved => this.saved.emit(saved)
    );
  }

  private getEmployeeField(): FormField {
    const contract = this.contract();
    const known = this.employee();
    const current = contract && {
      value: contract.employeeId,
      label: contract.employeeName || `#${contract.employeeId}`,
    };
    return {
      key: 'employeeId',
      type: 'select',
      label: this.t('contracts.columns.employee'),
      required: true,
      showAsCard: true,
      options: [known, current].filter(option => !!option),
      loadOptions: this.formOptions.employees(),
      section: 'employee',
      colSpan: 2,
    };
  }

  private getTermsFields(contract: Contract | null): FormField[] {
    const text = (key: string, params?: Record<string, string | number>) =>
      this.t(`contracts.form.${key}`, params);
    const section = 'terms';
    // Contracts of the other types can have an end date from before
    const hasEnd = ({ contractType }: FormValues) =>
      !!contract?.endDate || TYPES_WITH_END.includes(String(contractType));
    const endAfter = (months: number) => (values: FormValues) =>
      values['startDate']
        ? addDays(addMonths(String(values['startDate']), months), -1)
        : null;
    const reminderDays = contract && this.getReminderDays(contract);

    return [
      {
        key: 'contractType',
        type: 'select',
        label: this.t('contracts.columns.contractType'),
        required: true,
        options: CONTRACT_TYPES.map(({ value }) => ({
          value,
          label: this.t(getContractTypeLabelKey(value)),
        })),
        section,
        colSpan: contract ? 1 : 2,
      },
      {
        key: 'status',
        type: 'select',
        label: this.t('contracts.columns.status'),
        required: true,
        hidden: !contract,
        options: CONTRACT_STATUSES.filter(
          ({ value }) =>
            value !== 'Active' || this.isAdmin || contract?.status === 'Active'
        ).map(({ value }) => ({
          value,
          label: this.t(getContractStatusLabelKey(value)),
        })),
        section,
      },
      {
        key: 'startDate',
        type: 'datepicker',
        label: this.t('contracts.columns.startDate'),
        required: true,
        validator: value =>
          value && String(value) > getToday() ? text('startInFuture') : null,
        section,
      },
      {
        key: 'endDate',
        type: 'datepicker',
        label: this.t('contracts.columns.endDate'),
        required: !contract,
        validator: (value, { startDate }) =>
          value && startDate && String(value) <= String(startDate)
            ? text('endBeforeStart')
            : null,
        suggestions: [
          { label: text('sixMonths'), value: endAfter(6) },
          { label: text('oneYear'), value: endAfter(12) },
          { label: text('twoYears'), value: endAfter(24) },
        ],
        visibleWhen: hasEnd,
        section,
      },
      {
        key: 'salary',
        type: 'number',
        label: this.t('contracts.columns.salary'),
        prefixText: 'EUR',
        min: 0,
        section,
      },
      {
        key: 'reminderDays',
        type: 'select',
        label: text('reminder'),
        options: [
          ...[...new Set([...REMINDER_DAYS, reminderDays])]
            .filter(days => days !== null)
            .sort((a, b) => a - b)
            .map(days => ({
              value: days,
              label: text('reminderDays', { count: days }),
            })),
          { value: null, label: text('reminderNever') },
        ],
        validator: (days, { startDate, endDate }) =>
          days !== null &&
          startDate &&
          endDate &&
          addDays(String(endDate), -Number(days)) <= String(startDate)
            ? text('reminderBeforeStart')
            : null,
        visibleWhen: hasEnd,
        section,
      },
      {
        key: 'notes',
        type: 'textarea',
        label: text('notes'),
        maxLength: 1000,
        section,
        colSpan: 2,
      },
    ];
  }

  private getReminderDays(contract: Contract): number | null {
    return contract.endDate && contract.renewalReminderDate
      ? getDaysBetween(contract.renewalReminderDate, contract.endDate)
      : null;
  }

  private getReminderDate(values: FormValues): string | null {
    const { endDate, reminderDays } = values;
    if (endDate) {
      return typeof reminderDays === 'number'
        ? addDays(String(endDate), -reminderDays)
        : null;
    }
    // Not in the form without an end date: leave it as it is
    const contract = this.contract();
    return (!contract?.endDate && toDay(contract?.renewalReminderDate)) || null;
  }
}

function toDay(date?: string | null): string | null {
  return date?.split('T')[0] || null;
}
