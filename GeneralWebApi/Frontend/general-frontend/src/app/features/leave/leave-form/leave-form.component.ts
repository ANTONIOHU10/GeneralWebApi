// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-form/leave-form.component.ts
import { Component, computed, inject, input, output } from '@angular/core';
import {
  BaseFormComponent,
  FormConfig,
  FormValues,
} from '../../../Shared/components/base';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { LeaveService } from '@core/services/leave.service';
import { LEAVE_TYPES, LeaveBalance } from 'app/contracts/leave/leave.model';
import { countWorkingDays } from '../leave-period';

/**
 * Form to request leave
 */
@Component({
  selector: 'app-leave-form',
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
export class LeaveFormComponent {
  private leaveService = inject(LeaveService);
  private t = createTranslator();

  balances = input<LeaveBalance[]>([]);
  requested = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  readonly formData: FormValues = {
    type: 'Annual',
    startDate: null,
    endDate: null,
    reason: '',
  };

  formConfig = computed<FormConfig>(() => ({
    sections: [
      {
        key: 'leave',
        title: this.t('leave.form.leave'),
        description: this.t('leave.form.leaveDescription'),
        order: 0,
      },
    ],
    fields: [
      {
        key: 'type',
        type: 'select',
        label: this.t('common.type'),
        required: true,
        options: LEAVE_TYPES.map(value => ({
          value,
          label: this.t(`leave.types.${value}`),
        })),
        section: 'leave',
        colSpan: 2,
      },
      {
        key: 'startDate',
        type: 'datepicker',
        label: this.t('leave.form.startDate'),
        required: true,
        section: 'leave',
      },
      {
        key: 'endDate',
        type: 'datepicker',
        label: this.t('leave.form.endDate'),
        required: true,
        validator: (value, values) => this.checkPeriod(values),
        section: 'leave',
      },
      {
        key: 'reason',
        type: 'textarea',
        label: this.t('leave.form.reason'),
        maxLength: 500,
        rows: 3,
        section: 'leave',
        colSpan: 2,
      },
    ],
    summary: {
      title: this.t('leave.form.summary'),
      items: [
        { key: 'type' },
        { key: 'startDate' },
        { key: 'endDate' },
        {
          key: 'endDate',
          label: this.t('leave.columns.workingDays'),
          format: (value, values) => {
            const { start, end } = getPeriod(values);
            return start && end && start <= end
              ? String(countWorkingDays(start, end))
              : '';
          },
        },
        {
          key: 'type',
          label: this.t('leave.form.daysLeft'),
          format: (value, values) => {
            const balance = this.getBalance(values);
            return balance ? String(balance.remainingDays) : '';
          },
        },
      ],
    },
    submitButtonText: this.t('leave.request'),
  }));

  save(values: FormValues): void {
    const { start, end } = getPeriod(values);
    this.state.save(
      this.leaveService.create({
        type: String(values['type']),
        startDate: start,
        endDate: end,
        reason: String(values['reason'] ?? '').trim() || undefined,
      }),
      this.t('leave.requested'),
      () => this.requested.emit()
    );
  }

  /** Same rules as the API */
  private checkPeriod(values: FormValues): string | null {
    const { start, end } = getPeriod(values);
    if (!start || !end) return null;
    if (end < start) return this.t('leave.form.endBeforeStart');
    if (end.slice(0, 4) !== start.slice(0, 4)) {
      return this.t('leave.form.sameYear');
    }
    const days = countWorkingDays(start, end);
    if (!days) return this.t('leave.form.noWorkingDay');
    const left = this.getBalance(values)?.remainingDays ?? days;
    return days > left
      ? this.t('leave.form.notEnoughDays', { days, left })
      : null;
  }

  /** Annual leave of the requested year; other types have no limit */
  private getBalance(values: FormValues): LeaveBalance | undefined {
    if (values['type'] !== 'Annual') return undefined;
    const year = getPeriod(values).start.slice(0, 4);
    return this.balances().find(balance => String(balance.year) === year);
  }
}

function getPeriod(values: FormValues): { start: string; end: string } {
  const day = (key: string) => String(values[key] ?? '').slice(0, 10);
  return { start: day('startDate'), end: day('endDate') };
}
