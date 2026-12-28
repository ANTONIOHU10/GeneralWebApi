// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-benefits/employee-benefits.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  input,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { filter, take } from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseDatepickerComponent,
  BaseInputComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { BenefitService } from '@core/services/benefit.service';
import { LocaleService } from '@core/services/locale.service';
import {
  BenefitType,
  EmployeeBenefit,
} from 'app/contracts/benefits/benefit.model';
import {
  BenefitDraft,
  checkDraft,
  getBenefitName,
  toBenefit,
  toDraft,
} from './benefit-values';

/** Meal vouchers of every month make a long list */
const FIRST_ROWS = 8;

/**
 * What an employee gets besides the salary, with a form for managers and admins
 */
@Component({
  selector: 'app-employee-benefits',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseDatepickerComponent,
    BaseInputComponent,
    BaseSelectComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-benefits.component.html',
  styleUrl: './employee-benefits.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EmployeeBenefitsComponent {
  private benefitService = inject(BenefitService);
  private dialogService = inject(DialogService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  readonly employeeId = input.required<string>();
  readonly currency = input<string | null | undefined>();
  readonly canEdit = input(false);

  readonly state = new SaveState();
  private benefits = signal<EmployeeBenefit[] | null>(null);
  failed = signal(false);
  showAll = signal(false);

  private types = signal<BenefitType[]>([]);
  /** The one in the form, null for a new one */
  editing = signal<EmployeeBenefit | null>(null);
  draft = signal<BenefitDraft | null>(null);
  /** Errors are shown after the first attempt to save */
  private submitted = signal(false);

  rows = computed(() =>
    this.benefits()
      ?.slice(0, this.showAll() ? undefined : FIRST_ROWS)
      .map(benefit => ({
        benefit,
        name: getBenefitName(this.t, benefit.typeKey, benefit.typeName),
        period: this.getPeriod(benefit),
        ...this.getAmount(benefit),
      }))
  );
  hiddenCount = computed(
    () => (this.benefits()?.length ?? 0) - (this.rows()?.length ?? 0)
  );

  typeOptions = computed<SelectOption[]>(() =>
    this.types()
      // One that is not given anymore stays only where it is
      .filter(
        ({ id, isActive }) => isActive || id === this.editing()?.benefitTypeId
      )
      .map(({ id, key, name }) => ({
        value: id,
        label: getBenefitName(this.t, key, name),
      }))
  );
  kind = computed(
    () => this.types().find(({ id }) => id === this.draft()?.typeId)?.kind
  );
  /** The one of the benefit does not change with the salary */
  formCurrency = computed(
    () => this.editing()?.currency || this.currency() || 'EUR'
  );
  private problems = computed(() => checkDraft(this.draft()!, this.kind()));
  errors = computed(() =>
    this.submitted()
      ? Object.fromEntries(
          Object.entries(this.problems()).map(([k, key]) => [k, this.t(key)])
        )
      : {}
  );

  constructor() {
    effect(onCleanup => {
      const id = this.employeeId();
      this.benefits.set(null);
      this.failed.set(false);
      this.close();
      const request = this.benefitService.getByEmployee(id).subscribe({
        next: benefits => this.benefits.set(benefits),
        error: () => this.failed.set(true),
      });
      onCleanup(() => request.unsubscribe());
    });
  }

  open(benefit?: EmployeeBenefit): void {
    // Not kept, because an admin may add one in the meantime
    this.benefitService
      .getTypes()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: types => {
          this.types.set(types);
          this.submitted.set(false);
          this.editing.set(benefit ?? null);
          this.draft.set(toDraft(benefit));
          setTimeout(() =>
            document
              .getElementById('benefit-form')
              ?.scrollIntoView({ block: 'nearest' })
          );
        },
        error: () => this.failed.set(true),
      });
  }

  close(): void {
    this.draft.set(null);
    this.editing.set(null);
  }

  change(values: Partial<BenefitDraft>): void {
    this.draft.update(draft => draft && { ...draft, ...values });
  }

  submit(): void {
    this.submitted.set(true);
    const kind = this.kind();
    if (!kind || Object.keys(this.problems()).length) return;
    const editing = this.editing();
    this.state.save(
      this.benefitService.save(
        editing?.id ?? null,
        toBenefit(
          this.draft()!,
          kind,
          Number(this.employeeId()),
          editing?.version
        )
      ),
      this.t('benefits.title'),
      saved => {
        this.benefits.update(all =>
          [...(all ?? []).filter(({ id }) => id !== saved.id), saved].sort(
            (a, b) => b.startDate.localeCompare(a.startDate) || b.id - a.id
          )
        );
        this.close();
      }
    );
  }

  remove(benefit: EmployeeBenefit, name: string): void {
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message: this.t('benefits.deleteMessage', { name }),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.state.save(this.benefitService.remove(benefit.id), name, () => {
          this.benefits.update(
            all => all && all.filter(({ id }) => id !== benefit.id)
          );
          if (this.editing()?.id === benefit.id) this.close();
        })
      );
  }

  private getPeriod({ kind, startDate, endDate }: EmployeeBenefit): string {
    if (kind === 'Units') {
      const [year, month] = startDate.split('-').map(Number);
      return new Date(year, month - 1, 1).toLocaleDateString(
        this.localeService.getLocaleCode(),
        { month: 'long', year: 'numeric' }
      );
    }
    const start = this.localeService.formatDay(startDate);
    if (kind === 'OneTime') return start;
    return endDate
      ? `${start} – ${this.localeService.formatDay(endDate)}`
      : this.t('employees.history.since', { date: start });
  }

  private getAmount({ kind, amount, quantity, currency }: EmployeeBenefit): {
    amount: string;
    detail: string;
  } {
    const format = (value: number) =>
      /^[A-Z]{3}$/.test(currency)
        ? this.localeService.formatNumber(value, {
            style: 'currency',
            currency,
            minimumFractionDigits: 0,
            maximumFractionDigits: 2,
          })
        : `${this.localeService.formatNumber(value)} ${currency}`;
    switch (kind) {
      case 'Units':
        return {
          amount: format(amount * (quantity ?? 1)),
          detail: `${quantity} × ${format(amount)}`,
        };
      case 'Monthly':
        return { amount: format(amount), detail: this.t('benefits.perMonth') };
      default:
        return { amount: format(amount), detail: '' };
    }
  }
}
