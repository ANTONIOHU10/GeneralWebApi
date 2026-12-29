// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-import/employee-import.component.ts
import {
  Component,
  DestroyRef,
  computed,
  inject,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter, finalize } from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BasePaginationComponent,
  BaseTableComponent,
  PaginationConfig,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import {
  DialogService,
  NotificationService,
  UtilityService,
} from '../../../Shared/services';
import { LocalList } from '../../../Shared/utils/local-list';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import {
  EmployeeImportIssue,
  EmployeeImportPreview,
  EmployeeImportRow,
} from 'app/contracts/employees/employee.model';

/** Same limits as the API */
const LIMITS = { rows: 1000, size: 5 };

/** Texts of the columns that are not called employees.form.<field> */
const FIELD_LABELS: Record<string, string> = {
  hireDate: 'employees.detail.hireDate',
  employmentType: 'employees.detail.employmentType',
  department: 'employees.columns.department',
  position: 'employees.columns.position',
  manager: 'employees.detail.fields.manager',
  salary: 'employees.detail.salary',
};

/**
 * New employees from an Excel file: choose it, see what is in it, confirm
 */
@Component({
  selector: 'app-employee-import',
  standalone: true,
  imports: [
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BasePaginationComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-import.component.html',
  styleUrls: ['./employee-import.component.scss'],
})
export class EmployeeImportComponent {
  private employeeService = inject(EmployeeService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private utilityService = inject(UtilityService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();

  imported = output<void>();

  readonly limits = LIMITS;
  file = signal<File | null>(null);
  busy = signal(false);
  /** Why the chosen file cannot be used */
  problem = signal<EmployeeImportPreview | null>(null);
  list = new LocalList<EmployeeImportRow>(({ email }) => email);

  ready = computed(() => this.list.all().filter(row => !row.issues.length));
  wrongCount = computed(() => this.list.all().length - this.ready().length);
  problemText = computed(() => {
    const preview = this.problem();
    return preview?.problem
      ? this.t(`employees.import.problems.${preview.problem}`, {
          ...LIMITS,
          columns: preview.missingColumns
            .map(field => this.getLabel(field))
            .join(', '),
        })
      : '';
  });
  importText = computed(() => {
    const count = this.ready().length;
    return count === 1
      ? this.t('employees.import.confirmOne')
      : this.t('employees.import.confirm', { count });
  });

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'row',
      label: this.t('employees.import.row'),
      width: '7%',
      type: 'number',
      muted: true,
    },
    {
      key: 'firstName',
      label: this.t('employees.columns.name'),
      width: '23%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
    },
    {
      key: 'issues',
      label: this.t('employees.import.check'),
      width: '33%',
      type: 'custom',
      templateKey: 'status',
    },
    {
      key: 'position',
      label: this.t('employees.columns.position'),
      width: '18%',
      type: 'custom',
      templateKey: 'type',
    },
    {
      key: 'hireDate',
      label: this.t('employees.detail.hireDate'),
      width: '19%',
      type: 'custom',
      templateKey: 'date',
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  downloadTemplate(): void {
    this.employeeService
      .getImportTemplate(this.localeService.getCurrentLanguage())
      .subscribe({
        next: content =>
          this.utilityService.downloadFile(
            content,
            `${this.t('employees.import.templateName')}.xlsx`
          ),
        error: () => this.showError('employees.import.templateFailed'),
      });
  }

  async choose(picker: HTMLInputElement): Promise<void> {
    const chosen = picker.files?.[0];
    if (!chosen) return;

    if (!chosen.name.toLowerCase().endsWith('.xlsx')) {
      this.showError('employees.import.notExcel');
    } else if (chosen.size > LIMITS.size * 1024 * 1024) {
      this.showError('employees.import.tooLarge');
    } else {
      this.busy.set(true);
      try {
        // A copy: what is imported is what was checked, also if the file is
        // saved again in Excel in the meantime
        this.check(new File([await chosen.arrayBuffer()], chosen.name));
      } catch {
        this.busy.set(false);
        this.showError('employees.import.checkFailed');
      }
    }
    picker.value = ''; // The same file can be chosen again
  }

  import(): void {
    const file = this.file();
    const rows = this.ready().map(({ row }) => row);
    if (!file || !rows.length || this.busy()) return;

    const skipped = this.wrongCount();
    this.dialogService
      .confirm({
        title: this.importText(),
        message: [
          this.t('employees.import.confirmMessage', { count: rows.length }),
          ...(skipped
            ? [this.t('employees.import.confirmSkipped', { count: skipped })]
            : []),
        ].join('\n'),
        confirmText: this.importText(),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
        icon: 'upload_file',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.save(file, rows));
  }

  getIssue({ field, code, value, limit }: EmployeeImportIssue): string {
    const text = this.t(`employees.import.issues.${code}`, {
      value: value ?? '',
      limit: limit ?? '',
    });
    return `${this.getLabel(field)}: ${text}`;
  }

  formatDay(day?: string | null): string {
    return day ? this.localeService.formatDay(day) : '—';
  }

  private check(file: File): void {
    this.employeeService
      .previewImport(file)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: preview => {
          this.file.set(file);
          this.problem.set(preview.problem ? preview : null);
          // What has to be corrected comes first
          this.list.all.set([
            ...preview.rows.filter(row => row.issues.length),
            ...preview.rows.filter(row => !row.issues.length),
          ]);
          this.list.goToPage(1);
        },
        error: error =>
          this.showError('employees.import.checkFailed', error.message),
      });
  }

  private save(file: File, rows: number[]): void {
    this.busy.set(true);
    this.employeeService
      .importEmployees(file, rows)
      .pipe(finalize(() => this.busy.set(false)))
      .subscribe({
        next: ({ imported }) => {
          this.notificationService.success(
            this.t('employees.import.imported'),
            this.t('employees.import.importedMessage', { count: imported }),
            { duration: 5000 }
          );
          this.imported.emit();
        },
        error: error => {
          this.showError('employees.import.failed', error.message);
          this.check(file); // Shows what is different now
        },
      });
  }

  private getLabel(field: string): string {
    // A name and a phone number are also asked of the employee
    const prefix = field.startsWith('contact')
      ? `${this.t('employees.form.emergency')} – `
      : '';
    return prefix + this.t(FIELD_LABELS[field] ?? `employees.form.${field}`);
  }

  private showError(titleKey: string, message = ''): void {
    this.notificationService.error(this.t(titleKey, LIMITS), message, {
      duration: 5000,
    });
  }
}
