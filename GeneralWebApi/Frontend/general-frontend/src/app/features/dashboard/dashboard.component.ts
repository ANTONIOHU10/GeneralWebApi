// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/dashboard/dashboard.component.ts
import {
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router, RouterModule } from '@angular/router';
import { Observable, Subject, of } from 'rxjs';
import {
  catchError,
  distinctUntilChanged,
  filter,
  map,
  takeUntil,
} from 'rxjs/operators';
import {
  BaseAvatarComponent,
  BaseButtonComponent,
  BasePrivatePageContainerComponent,
  BaseTableComponent,
  TableColumn,
  TableConfig,
} from '../../Shared/components/base';
import { getInitials } from '../../Shared/utils/initials';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { AuditLogService } from '@core/services/audit-log.service';
import { AuthService } from '@core/services/auth.service';
import { ContractApprovalService } from '@core/services/contract-approval.service';
import { ContractService } from '@core/services/contract.service';
import { DepartmentService } from '@core/services/department.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { asUtc, getDaysPast } from '@core/utils/date.util';
import { Contract } from 'app/contracts/contracts/contract.model';
import { Approval, toApproval } from '../approvals/approval';
import { ApprovalDueComponent } from '../approvals/approval-due/approval-due.component';
import { getContractTypeLabelKey } from '../contracts/contract-status';
import { Activity, toActivity } from './activity';

const ROWS = 3;
const ACTIVITIES = 6;

interface Stat {
  labelKey: string;
  value: number | null;
  noteKey: string;
  noteCount: number;
  route: string;
}

// The services add the total to the response without declaring it
interface PagedResponse<T> {
  data?: T[];
  pagination?: { totalItems: number };
}

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [
    CommonModule,
    RouterModule,
    ApprovalDueComponent,
    BaseAvatarComponent,
    BaseButtonComponent,
    BasePrivatePageContainerComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss'],
})
export class DashboardComponent implements OnInit, OnDestroy {
  private approvalService = inject(ContractApprovalService);
  private auditLogService = inject(AuditLogService);
  private contractService = inject(ContractService);
  private departmentService = inject(DepartmentService);
  private employeeService = inject(EmployeeService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private router = inject(Router);
  private destroy$ = new Subject<void>();

  // Only these roles may add employees and read audit logs and contract ends
  readonly canManage = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  // Undefined: still loading, null: could not be loaded
  private employeeCount = signal<number | null | undefined>(undefined);
  private contractCount = signal<number | null | undefined>(undefined);
  private departmentCount = signal<number | null | undefined>(undefined);
  private departmentLevels = signal(0);
  approvals = signal<Approval[] | null | undefined>(undefined);
  ending = signal<Contract[] | null | undefined>(undefined);
  activities = signal<Activity[] | null | undefined>(undefined);

  firstApprovals = computed(() => (this.approvals() ?? []).slice(0, ROWS));
  firstContracts = computed(() => (this.ending() ?? []).slice(0, ROWS));

  stats = computed<Stat[]>(() => {
    const late = (this.approvals() ?? []).filter(
      ({ daysLate }) => (daysLate ?? 0) > 0
    ).length;
    const ending = this.ending()?.length ?? 0;
    const levels = this.departmentLevels();
    return [
      {
        labelKey: 'dashboard.stats.employees',
        value: this.employeeCount() ?? null,
        noteKey: 'dashboard.stats.allRecords',
        noteCount: 0,
        route: '/private/employees',
      },
      {
        labelKey: 'dashboard.stats.activeContracts',
        value: this.contractCount() ?? null,
        noteKey: this.ending()
          ? ending === 1
            ? 'dashboard.stats.oneEnding'
            : 'dashboard.stats.ending'
          : 'dashboard.stats.running',
        noteCount: ending,
        route: '/private/contracts',
      },
      {
        labelKey: 'dashboard.stats.departments',
        value: this.departmentCount() ?? null,
        noteKey:
          levels > 1 ? 'dashboard.stats.levels' : 'dashboard.stats.allRecords',
        noteCount: levels,
        route: '/private/departments',
      },
      {
        labelKey: 'dashboard.stats.pendingApprovals',
        value: this.approvals()?.length ?? null,
        noteKey: late
          ? late === 1
            ? 'dashboard.stats.oneOverdue'
            : 'dashboard.stats.overdue'
          : 'dashboard.stats.noneOverdue',
        noteCount: late,
        route: '/private/approvals',
      },
    ];
  });

  readonly getInitials = getInitials;
  readonly getTypeLabelKey = getContractTypeLabelKey;

  approvalColumns: TableColumn[] = [];
  contractColumns: TableColumn[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false,
    showPagination: false,
    showSearch: false,
    showActions: false, // The link is in a column
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.initializeTables());

    this.loadData();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initializeTables(): void {
    const t = (key: string) => this.translationService.translate(key);
    const name: TableColumn = {
      key: 'employeeName',
      label: t('approvals.columns.employee'),
      width: '42%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
    };
    const link: TableColumn = {
      key: 'actions',
      label: '',
      width: '16%',
      align: 'right',
      type: 'custom',
      templateKey: 'actions',
    };
    this.approvalColumns = [
      name,
      {
        key: 'stepName',
        label: t('approvals.columns.step'),
        width: '24%',
        type: 'text',
      },
      {
        key: 'dueDate',
        label: t('approvals.columns.dueDate'),
        width: '18%',
        type: 'custom',
        templateKey: 'date',
      },
      link,
    ];
    this.contractColumns = [
      name,
      {
        key: 'endDate',
        label: t('contracts.columns.endDate'),
        width: '24%',
        type: 'date',
      },
      {
        key: 'remaining',
        label: t('dashboard.ending.remaining'),
        width: '18%',
        type: 'custom',
        templateKey: 'status',
      },
      link,
    ];
  }

  /**
   * Every part appears as soon as it is loaded, and a failed one leaves the
   * others alone
   */
  private loadData(): void {
    const one = { pageNumber: 1, pageSize: 1 }; // Only the total is needed

    this.load(this.employeeService.getEmployees(one), response =>
      this.employeeCount.set(getTotal(response))
    );
    this.load(
      this.contractService.getContracts({ ...one, status: 'Active' }),
      response => this.contractCount.set(getTotal(response))
    );
    this.load(
      this.departmentService.getDepartments({
        ...one,
        sortBy: 'Level',
        sortDescending: true,
      }),
      response => {
        this.departmentCount.set(getTotal(response));
        this.departmentLevels.set(response?.data?.[0]?.level ?? 0);
      }
    );
    this.load(
      this.approvalService
        .getPendingApprovals({ pageNumber: 1, pageSize: 1000 })
        .pipe(map(({ data }) => (data ?? []).map(toApproval).sort(byDueDate))),
      approvals => this.approvals.set(approvals)
    );

    if (!this.canManage) return;
    this.load(this.contractService.getExpiringContracts(30), contracts =>
      this.ending.set(contracts)
    );
    this.load(
      this.auditLogService.getAuditLogs({
        isSuccess: true,
        pageNumber: 1,
        pageSize: 100, // Many entries are not shown, such as sign-ins
      }),
      result =>
        this.activities.set(
          result &&
            result.items
              .map(toActivity)
              .filter(activity => activity !== null)
              .slice(0, ACTIVITIES)
        )
    );
  }

  private load<T>(
    request: Observable<T>,
    show: (result: T | null) => void
  ): void {
    request
      .pipe(
        catchError(() => of(null)),
        takeUntil(this.destroy$)
      )
      .subscribe(show);
  }

  /**
   * Text of an empty section: loading, failed or really empty
   */
  getEmptyKey(items: unknown[] | null | undefined, emptyKey: string): string {
    if (items === undefined) return 'common.loading';
    return items ? emptyKey : 'dashboard.loadFailed';
  }

  getRemainingText({ endDate }: Contract): string {
    const days = -getDaysPast(endDate!);
    if (days <= 0)
      return this.translationService.translate('approvals.due.today');
    return this.translationService.translate(
      days === 1 ? 'dashboard.ending.oneDay' : 'dashboard.ending.days',
      { count: days }
    );
  }

  getActivityText({ textKey, entityKey }: Activity): string {
    return this.translationService.translate(
      textKey,
      entityKey
        ? { entity: this.translationService.translate(entityKey) }
        : undefined
    );
  }

  formatTime(time: string): string {
    return this.localeService.formatTimeOrDay(asUtc(time));
  }

  addEmployee(): void {
    this.router.navigate(['/private/employees'], {
      queryParams: { view: 'add' },
    });
  }

  onApprovalClick(approval: unknown): void {
    this.router.navigate(['/private/approvals', (approval as Approval).id]);
  }

  onContractClick(contract: unknown): void {
    this.router.navigate(['/private/contracts'], {
      queryParams: { contractId: (contract as Contract).id },
    });
  }
}

function getTotal(response: PagedResponse<unknown> | null): number | null {
  return response?.pagination?.totalItems ?? null;
}

/** The most urgent first, without a date last */
function byDueDate(a: Approval, b: Approval): number {
  return (a.dueDate ?? '9999').localeCompare(b.dueDate ?? '9999');
}
