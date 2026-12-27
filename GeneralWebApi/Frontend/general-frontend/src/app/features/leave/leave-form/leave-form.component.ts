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
import { LocaleService } from '@core/services/locale.service';
import {
  DAY_PARTS,
  Holiday,
  LEAVE_TYPES,
  LeaveBalance,
} from 'app/contracts/leave/leave.model';
import { countWorkingDays, getHolidayName, getHolidays } from '../leave-period';

/** Value of the option for whole days: an empty one would look like no choice */
const WHOLE_DAY = 'Full';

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
  private localeService = inject(LocaleService);
  private t = createTranslator();

  balances = input<LeaveBalance[]>([]);
  holidays = input<Holiday[]>([]);
  requested = output<void>();
  cancelled = output<void>();

  readonly state = new SaveState();
  readonly formData: FormValues = {
    type: 'Annual',
    startDate: null,
    endDate: null,
    dayPart: WHOLE_DAY,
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
        key: 'dayPart',
        type: 'select',
        label: this.t('leave.form.dayPart'),
        options: [WHOLE_DAY, ...DAY_PARTS].map(value => ({
          value,
          label: this.t(`leave.dayParts.${value}`),
        })),
        visibleWhen: values => {
          const { start, end } = getPeriod(values);
          return !!start && start === end;
        },
        section: 'leave',
        colSpan: 2,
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
              ? this.localeService.formatNumber(this.countDays(values))
              : '';
          },
        },
        {
          key: 'endDate',
          label: this.t('leave.form.holidays'),
          format: (value, values) => {
            const { start, end } = getPeriod(values);
            return getHolidays(start, end, this.holidays())
              .map(holiday => getHolidayName(holiday, this.t))
              .join(', ');
          },
        },
        {
          key: 'type',
          label: this.t('leave.form.daysLeft'),
          format: (value, values) => {
            const balance = this.getBalance(values);
            return balance
              ? this.localeService.formatNumber(balance.remainingDays)
              : '';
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
        dayPart: getDayPart(values),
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
    const days = this.countDays(values);
    if (!days) return this.t('leave.form.noWorkingDay');
    const left = this.getBalance(values)?.remainingDays ?? days;
    return days > left
      ? this.t('leave.form.notEnoughDays', {
          days: this.localeService.formatNumber(days),
          left: this.localeService.formatNumber(left),
        })
      : null;
  }

  private countDays(values: FormValues): number {
    const { start, end } = getPeriod(values);
    const days = countWorkingDays(start, end, this.holidays());
    return getDayPart(values) ? days / 2 : days;
  }

  /** Annual leave of the requested year; other types have no limit */
  private getBalance(values: FormValues): LeaveBalance | undefined {
    if (values['type'] !== 'Annual') return undefined;
    const year = getPeriod(values).start.slice(0, 4);
    return this.balances().find(balance => String(balance.year) === year);
  }
}

/** Undefined for whole days */
function getDayPart(values: FormValues): string | undefined {
  const { start, end } = getPeriod(values);
  const part = values['dayPart'];
  return start === end && part && part !== WHOLE_DAY ? String(part) : undefined;
}

function getPeriod(values: FormValues): { start: string; end: string } {
  const day = (key: string) => String(values[key] ?? '').slice(0, 10);
  return { start: day('startDate'), end: day('endDate') };
}
