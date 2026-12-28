// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/benefit-batch/benefit-batch.component.ts
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, of, timer } from 'rxjs';
import {
  catchError,
  debounce,
  filter,
  startWith,
  switchMap,
  take,
} from 'rxjs/operators';
import {
  BaseButtonComponent,
  BaseDatepickerComponent,
  BaseErrorComponent,
  BaseInputComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  SelectOption,
} from '../../Shared/components/base';
import { DialogService } from '../../Shared/services';
import { FormOptionsService } from '../../Shared/services/form-options.service';
import { SaveState } from '../../Shared/utils/save-state';
import { createTranslator } from '../../Shared/utils/translator';
import { BenefitService } from '@core/services/benefit.service';
import { LocaleService } from '@core/services/locale.service';
import { BenefitType } from 'app/contracts/benefits/benefit.model';
import { getToday } from '../contracts/contract-dates';
import { getBenefitName } from '../employees/employee-benefits/benefit-values';
import { BatchRow, checkRows, toBatch, toRows } from './batch-values';

const ROWS = 50;

/**
 * Gives a benefit to many employees at once, such as the meal vouchers of a
 * month, whose number is estimated, or a bonus for a department
 */
@Component({
  selector: 'app-benefit-batch',
  standalone: true,
  imports: [
    FormsModule,
    BaseButtonComponent,
    BaseDatepickerComponent,
    BaseErrorComponent,
    BaseInputComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
  ],
  templateUrl: './benefit-batch.component.html',
  styleUrl: './benefit-batch.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BenefitBatchComponent {
  private benefitService = inject(BenefitService);
  private dialogService = inject(DialogService);
  private formOptions = inject(FormOptionsService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  protected t = createTranslator();
  private load$ = new Subject<void>();

  readonly state = new SaveState();
  private types = signal<BenefitType[]>([]);
  typeId = signal<number | null>(null);
  departmentId = signal<number | null>(null);
  startDate = signal(getToday());
  endDate = signal('');
  amount = signal('');
  note = signal('');

  departmentSearch$ = new Subject<string>();
  private foundDepartments = signal<SelectOption[]>([]);
  departmentOptions = computed<SelectOption[]>(() => [
    { value: null, label: this.t('benefits.batch.allDepartments') },
    ...this.foundDepartments(),
  ]);
  typeOptions = computed<SelectOption[]>(() =>
    this.types()
      .filter(({ isActive }) => isActive)
      .map(type => ({ value: type.id, label: this.getName(type) }))
  );
  private type = computed(() =>
    this.types().find(({ id }) => id === this.typeId())
  );
  kind = computed(() => this.type()?.kind ?? 'OneTime');

  loading = signal(false);
  error = signal<string | null>(null);
  tooMany = signal(false);
  /** null until a type and a day are chosen */
  rows = signal<BatchRow[] | null>(null);
  search = signal('');
  private limit = signal(ROWS);

  check = computed(() =>
    checkRows(this.rows() ?? [], this.kind(), this.amount())
  );
  totals = computed(() =>
    this.check()
      .totals.map(({ currency, amount }) =>
        this.localeService.formatNumber(amount, {
          style: 'currency',
          currency,
          minimumFractionDigits: 0,
          maximumFractionDigits: 2,
        })
      )
      .join(' + ')
  );
  private matching = computed(() => {
    const term = this.search().trim().toLocaleLowerCase();
    return (this.rows() ?? []).filter(({ employee }) =>
      employee.employeeName.toLocaleLowerCase().includes(term)
    );
  });
  shown = computed(() => this.matching().slice(0, this.limit()));
  hiddenCount = computed(() => this.matching().length - this.shown().length);
  allSelected = computed(
    () =>
      this.matching().length > 0 &&
      this.matching().every(({ selected }) => selected)
  );

  constructor() {
    this.benefitService
      .getTypes()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: types => this.types.set(types),
        error: (error: Error) => this.error.set(error.message),
      });

    this.departmentSearch$
      .pipe(
        debounce(term => timer(term ? 300 : 0)),
        switchMap(term =>
          this.formOptions
            .departments()(term.trim())
            .pipe(catchError(() => of([] as SelectOption[])))
        ),
        takeUntilDestroyed()
      )
      .subscribe(options => {
        // Keep the chosen one, so that the name can still be shown
        const chosen = this.foundDepartments().filter(
          ({ value }) =>
            value === this.departmentId() &&
            !options.some(option => option.value === value)
        );
        this.foundDepartments.set([...chosen, ...options]);
      });

    this.load$
      .pipe(
        switchMap(() => {
          const typeId = this.typeId();
          const end = this.kind() === 'Monthly' ? this.endDate() : '';
          if (!typeId || !this.startDate() || (end && end < this.startDate())) {
            return of(null);
          }
          this.loading.set(true);
          return this.benefitService
            .previewBatch({
              benefitTypeId: typeId,
              startDate: this.startDate(),
              endDate: end || undefined,
              departmentId: this.departmentId() ?? undefined,
            })
            .pipe(
              catchError((error: Error) => {
                this.error.set(error.message);
                return of(null);
              }),
              startWith(undefined)
            );
        }),
        takeUntilDestroyed()
      )
      .subscribe(preview => {
        if (preview === undefined) return; // Not there yet
        this.loading.set(false);
        if (!preview) return;
        this.tooMany.set(preview.tooMany);
        this.rows.set(toRows(preview.employees, this.kind()));
        // A voucher has the same value every month, a bonus does not
        if (this.kind() === 'Units' && !this.amount() && preview.lastAmount) {
          this.amount.set(String(preview.lastAmount));
        }
      });
  }

  /** What was typed in the rows belongs to the old list */
  load(): void {
    this.rows.set(null);
    this.loading.set(false);
    this.error.set(null);
    this.tooMany.set(false);
    this.limit.set(ROWS);
    this.load$.next();
  }

  changeType(id: number): void {
    this.typeId.set(id);
    this.amount.set('');
    this.load();
  }

  changeDepartment(id: number | null): void {
    this.departmentId.set(id);
    this.load();
  }

  changeStart(day: string): void {
    this.startDate.set(day);
    this.load();
  }

  changeEnd(day: string): void {
    this.endDate.set(day);
    this.load();
  }

  changeRow(id: number, values: Partial<BatchRow>): void {
    this.rows.update(
      rows =>
        rows &&
        rows.map(row =>
          row.employee.employeeId === id ? { ...row, ...values } : row
        )
    );
  }

  /** Those that the search finds, also below the shown ones */
  selectAll(selected: boolean): void {
    const ids = new Set(this.matching().map(r => r.employee.employeeId));
    this.rows.update(
      rows =>
        rows &&
        rows.map(row =>
          ids.has(row.employee.employeeId) ? { ...row, selected } : row
        )
    );
  }

  changeSearch(term: string): void {
    this.search.set(term);
    this.limit.set(ROWS);
  }

  showMore(): void {
    this.limit.update(limit => limit + ROWS);
  }

  submit(): void {
    const { count, wrong } = this.check();
    const type = this.type();
    if (!type || !count || wrong.size || this.state.saving()) return;
    const batch = toBatch(this.rows()!, type.kind, {
      typeId: type.id,
      startDate: this.startDate(),
      endDate: this.endDate(),
      amount: this.amount(),
      note: this.note(),
    });
    const name = this.getName(type);
    this.dialogService
      .confirm({
        title: this.t('benefits.batch.confirmTitle', { name }),
        message: this.t('benefits.batch.confirmMessage', {
          count,
          total: this.totals(),
        }),
        confirmText: this.t('benefits.batch.give'),
        cancelText: this.t('common.cancel'),
      })
      .pipe(take(1), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.state.save(this.benefitService.saveBatch(batch), name, () => {
          this.note.set('');
          this.load(); // Shows who has it now
        })
      );
  }

  private getName({ key, name }: BenefitType): string {
    return getBenefitName(this.t, key, name);
  }
}
