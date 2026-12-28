// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/company-settings/company-settings.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { filter, take } from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseCheckboxComponent,
  BaseDatepickerComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
} from '../../Shared/components/base';
import { DialogService } from '../../Shared/services';
import { SaveState } from '../../Shared/utils/save-state';
import { createTranslator } from '../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  CompanyHoliday,
  CompanySettings,
  CompanySettingsService,
} from '@core/services/company-settings.service';
import { BenefitTypesComponent } from './benefit-types/benefit-types.component';
import { getToday } from '../contracts/contract-dates';

// Same limits as the API
const LIMITS = {
  annualLeaveDays: [20, 60],
  cleanUpAfterDays: [30, 3650],
  anonymizeAfterYears: [5, 50],
  contributionPercent: [0, 60],
} as const;
const MAX_HOLIDAYS = 40;

type NumberKey = keyof typeof LIMITS;

interface HolidayRow {
  id: number;
  name: string;
  /** With a year also when it is for every year */
  date: string;
  everyYear: boolean;
}

/** What is typed; an empty number is null */
interface Draft extends Record<NumberKey, number | null> {
  ownReasonsUntil: string;
  holidays: HolidayRow[];
}

/**
 * Rules of the company that an admin changes without a new release
 */
@Component({
  selector: 'app-company-settings',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseCheckboxComponent,
    BaseDatepickerComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BenefitTypesComponent,
    TranslatePipe,
  ],
  templateUrl: './company-settings.component.html',
  styleUrl: './company-settings.component.scss',
})
export class CompanySettingsComponent {
  private settingsService = inject(CompanySettingsService);
  private dialogService = inject(DialogService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();
  private nextId = 0;

  readonly state = new SaveState();
  readonly maxHolidays = MAX_HOLIDAYS;

  saved = signal<CompanySettings | null>(null);
  draft = signal<Draft | null>(null);
  loadError = signal<string | null>(null);

  changed = computed(() => {
    const saved = this.saved();
    const draft = this.draft();
    return (
      !!saved &&
      !!draft &&
      describe(this.toSettings(draft, saved)) !== describe(saved)
    );
  });

  /** Error of each field, by its key or the ID of the holiday */
  errors = computed<Record<string, string>>(() => {
    const saved = this.saved();
    const draft = this.draft();
    const errors: Record<string, string> = {};
    if (!saved || !draft) return errors;

    for (const key of Object.keys(LIMITS) as NumberKey[]) {
      const [min, max] = LIMITS[key];
      const value = draft[key];
      // A default outside of the limits can stay
      if (value === saved[key]) continue;
      if (
        value === null ||
        !Number.isInteger(value) ||
        value < min ||
        value > max
      ) {
        errors[key] = this.t('companySettings.errors.range', { min, max });
      }
    }
    if (!isDay(draft.ownReasonsUntil)) {
      errors['ownReasonsUntil'] = this.t('companySettings.errors.day');
    }
    const days = draft.holidays.map(toDay);
    draft.holidays.forEach((row, index) => {
      if (!row.name.trim()) {
        errors[`name-${row.id}`] = this.t('companySettings.errors.name');
      }
      if (!isDay(row.date)) {
        errors[`date-${row.id}`] = this.t('companySettings.errors.day');
      } else if (days.indexOf(days[index]) < index) {
        errors[`date-${row.id}`] = this.t('companySettings.errors.twice');
      }
    });
    return errors;
  });
  valid = computed(() => !Object.keys(this.errors()).length);

  constructor() {
    this.load();
  }

  load(): void {
    this.loadError.set(null);
    this.settingsService
      .getSettings()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: settings => this.show(settings),
        error: (error: Error) => this.loadError.set(error.message),
      });
  }

  setNumber(key: NumberKey, value: unknown): void {
    const text = String(value ?? '').trim();
    this.change({ [key]: text ? Number(text) : null });
  }

  change(values: Partial<Draft>): void {
    this.draft.update(draft => draft && { ...draft, ...values });
  }

  addHoliday(): void {
    const row = { id: this.nextId++, name: '', date: '', everyYear: true };
    this.change({ holidays: [...this.draft()!.holidays, row] });
    setTimeout(() =>
      document.getElementById(`holiday-name-${row.id}`)?.focus()
    );
  }

  changeHoliday(id: number, values: Partial<HolidayRow>): void {
    this.change({
      holidays: this.draft()!.holidays.map(row =>
        row.id === id ? { ...row, ...values } : row
      ),
    });
  }

  removeHoliday(id: number): void {
    this.change({
      holidays: this.draft()!.holidays.filter(row => row.id !== id),
    });
  }

  reset(): void {
    this.show(this.saved()!);
  }

  submit(): void {
    const saved = this.saved();
    const draft = this.draft();
    if (!saved || !draft || !this.changed() || !this.valid()) return;
    const settings = this.toSettings(draft, saved);

    // Data of more people can then be deleted for good
    const shorter =
      settings.cleanUpAfterDays < saved.cleanUpAfterDays ||
      settings.anonymizeAfterYears < saved.anonymizeAfterYears;
    if (!shorter) {
      this.save(settings);
      return;
    }
    this.dialogService
      .confirm({
        title: this.t('companySettings.shorter.title'),
        message: this.t('companySettings.shorter.message'),
        confirmText: this.t('common.save'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.save(settings));
  }

  private save(settings: CompanySettings): void {
    this.state.save(
      this.settingsService.update(settings),
      this.t('companySettings.title'),
      result => this.show(result)
    );
  }

  private show(settings: CompanySettings): void {
    this.saved.set(settings);
    this.draft.set({
      annualLeaveDays: settings.annualLeaveDays,
      cleanUpAfterDays: settings.cleanUpAfterDays,
      anonymizeAfterYears: settings.anonymizeAfterYears,
      contributionPercent: settings.contributionPercent,
      ownReasonsUntil: settings.ownReasonsUntil,
      holidays: settings.companyHolidays.map(({ day, name }) => {
        const everyYear = day.length === 5;
        // 29 February needs a leap year
        const year = day === '02-29' ? '2028' : getToday().slice(0, 4);
        return {
          id: this.nextId++,
          name,
          date: everyYear ? `${year}-${day}` : day,
          everyYear,
        };
      }),
    });
  }

  private toSettings(draft: Draft, saved: CompanySettings): CompanySettings {
    return {
      annualLeaveDays: draft.annualLeaveDays ?? NaN,
      cleanUpAfterDays: draft.cleanUpAfterDays ?? NaN,
      anonymizeAfterYears: draft.anonymizeAfterYears ?? NaN,
      contributionPercent: draft.contributionPercent ?? NaN,
      ownReasonsUntil: draft.ownReasonsUntil,
      companyHolidays: draft.holidays.map(row => ({
        day: toDay(row),
        name: row.name.trim(),
      })),
      version: saved.version,
    };
  }
}

function isDay(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value);
}

function toDay({ date, everyYear }: HolidayRow): string {
  return everyYear ? date.slice(5) : date;
}

/** The order of the holidays does not matter */
function describe(settings: CompanySettings): string {
  const compare = (a: CompanyHoliday, b: CompanyHoliday) =>
    a.day.localeCompare(b.day);
  return JSON.stringify([
    settings.annualLeaveDays,
    settings.cleanUpAfterDays,
    settings.anonymizeAfterYears,
    settings.contributionPercent,
    settings.ownReasonsUntil,
    [...settings.companyHolidays]
      .sort(compare)
      .map(({ day, name }) => [day, name]),
  ]);
}
