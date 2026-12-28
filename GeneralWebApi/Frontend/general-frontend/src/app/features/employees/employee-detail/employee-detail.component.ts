// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-detail/employee-detail.component.ts
import {
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterModule } from '@angular/router';
import { Subject } from 'rxjs';
import { filter, take } from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDropdownComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  DropdownItem,
} from '../../../Shared/components/base';
import {
  DialogService,
  OperationNotificationService,
} from '../../../Shared/services';
import { DetailState } from '../../../Shared/utils/detail-state';
import { operationDone } from '../../../Shared/utils/operation-done';
import { createRouteId } from '../../../Shared/utils/route-id';
import { createTranslator } from '../../../Shared/utils/translator';
import { AuthService } from '@core/services/auth.service';
import { BreadcrumbService } from '@core/services/breadcrumb.service';
import { ContractService } from '@core/services/contract.service';
import { EmployeeService } from '@core/services/employee.service';
import { LeaveService } from '@core/services/leave.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { EmployeeFacade } from '@store/employee/employee.facade';
import { Contract } from 'app/contracts/contracts/contract.model';
import { Employee } from 'app/contracts/employees/employee.model';
import { LeaveBalance } from 'app/contracts/leave/leave.model';
import {
  getContractStatusLabelKey,
  getContractStatusVariant,
  getContractTypeLabelKey,
} from '../../contracts/contract-status';
import { EmployeeBenefitsComponent } from '../employee-benefits/employee-benefits.component';
import { EmployeeFormComponent } from '../employee-form/employee-form.component';
import {
  getEmploymentTypeLabelKey,
  getStatusLabelKey,
  getStatusVariant,
} from '../employee-status';
import { createPersonalDataExport } from '../personal-data-export';
import { EmploymentPeriod, toPeriods } from './employment-history';

/**
 * Page of one employee: the details, or the form to edit them
 */
@Component({
  selector: 'app-employee-detail',
  standalone: true,
  imports: [
    RouterModule,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDropdownComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    EmployeeBenefitsComponent,
    EmployeeFormComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-detail.component.html',
  styleUrls: ['./employee-detail.component.scss'],
})
export class EmployeeDetailComponent {
  private router = inject(Router);
  private employeeFacade = inject(EmployeeFacade);
  private employeeService = inject(EmployeeService);
  private contractService = inject(ContractService);
  private leaveService = inject(LeaveService);
  private dialogService = inject(DialogService);
  private operationNotification = inject(OperationNotificationService);
  private breadcrumbService = inject(BreadcrumbService);
  private localeService = inject(LocaleService);
  private personalData = createPersonalDataExport();
  private t = createTranslator();

  readonly getStatusVariant = getStatusVariant;
  readonly getStatusLabelKey = getStatusLabelKey;
  readonly getEmploymentTypeLabelKey = getEmploymentTypeLabelKey;
  readonly getContractStatusVariant = getContractStatusVariant;
  readonly getContractStatusLabelKey = getContractStatusLabelKey;
  readonly getContractTypeLabelKey = getContractTypeLabelKey;

  // Same rules as the API
  private roles = inject(AuthService).getRolesFromToken();
  readonly canDelete = this.roles.includes('Admin');
  readonly canEdit = this.canDelete || this.roles.includes('Manager');

  private route = createRouteId();
  readonly state = new DetailState<Employee>({
    ...this.route,
    find: id => this.employeeService.getEmployeeById(id),
    canEdit: ({ anonymizedAt }) => this.canEdit && !anonymizedAt,
  });

  contracts = signal<Contract[] | null>(null);
  contractsFailed = signal(false);

  /** Latest first, empty when nothing changed since it is recorded */
  history = signal<EmploymentPeriod[] | null>(null);
  historyFailed = signal(false);

  /** Empty for those who may not see it */
  leaveBalances = signal<LeaveBalance[]>([]);
  leaveBalancesFailed = signal(false);

  fullName = computed(() => {
    const employee = this.state.item();
    return employee ? `${employee.firstName} ${employee.lastName}` : '';
  });

  job = computed(() =>
    [this.state.item()?.position, this.state.item()?.department]
      .filter(Boolean)
      .join(' · ')
  );

  address = computed(() => {
    const address = this.state.item()?.address;
    return [
      address?.street,
      [address?.zipCode, address?.city].filter(Boolean).join(' '),
      address?.country,
    ]
      .filter(Boolean)
      .join(', ');
  });

  menuItems = computed<DropdownItem[]>(() => [
    ...(this.state.item()?.anonymizedAt
      ? []
      : [
          {
            label: this.t('onboarding.title'),
            icon: 'checklist',
            onClick: () => this.openChecklists(),
          },
        ]),
    ...(this.canDelete
      ? [
          {
            label: this.t('employees.personalData.export'),
            icon: 'download',
            disabled: this.personalData.exporting(),
            onClick: () =>
              this.personalData.start(this.state.item()!.id, this.fullName()),
          },
          {
            label: this.t('common.delete'),
            icon: 'delete',
            danger: true,
            onClick: () => this.delete(),
          },
        ]
      : []),
  ]);

  constructor() {
    const destroy$ = new Subject<void>();
    inject(DestroyRef).onDestroy(() => {
      this.breadcrumbService.pageName.set('');
      destroy$.next();
    });

    this.employeeFacade.clearError(); // An error of the list is not one of this page
    this.operationNotification.setup({
      error$: this.employeeFacade.error$,
      operationInProgress$: this.employeeFacade.operationInProgress$,
      destroy$,
      autoShowLoading: true,
    });
    operationDone(this.employeeFacade, 'delete')
      .pipe(
        filter(error => !error),
        takeUntilDestroyed()
      )
      .subscribe(() =>
        this.router.navigate(['/private/employees'], { replaceUrl: true })
      );

    effect(() => this.breadcrumbService.pageName.set(this.fullName()));
    effect(onCleanup => {
      const employee = this.state.item();
      this.contracts.set(null);
      this.contractsFailed.set(false);
      if (!employee || employee.personalDataHidden) return;
      const request = this.contractService
        .getContractsByEmployee(Number(employee.id))
        .subscribe({
          next: contracts =>
            this.contracts.set(
              [...contracts].sort((a, b) =>
                b.startDate.localeCompare(a.startDate)
              )
            ),
          error: () => this.contractsFailed.set(true),
        });
      onCleanup(() => request.unsubscribe());
    });
    effect(onCleanup => {
      const employee = this.state.item();
      this.history.set(null);
      this.historyFailed.set(false);
      if (!employee || employee.personalDataHidden) return;
      const request = this.employeeService
        .getEmploymentHistory(employee.id)
        .subscribe({
          next: changes => this.history.set(toPeriods(changes)),
          error: () => this.historyFailed.set(true),
        });
      onCleanup(() => request.unsubscribe());
    });
    effect(onCleanup => {
      const id = this.route.id();
      this.leaveBalances.set([]);
      this.leaveBalancesFailed.set(false);
      if (!id) return;
      const request = this.leaveService.getBalances(Number(id)).subscribe({
        next: balances => this.leaveBalances.set(balances),
        error: () => this.leaveBalancesFailed.set(true),
      });
      onCleanup(() => request.unsubscribe());
    });
  }

  openHierarchy(): void {
    this.router.navigate([
      '/private/employees',
      this.state.item()!.id,
      'hierarchy',
    ]);
  }

  private openChecklists(): void {
    this.router.navigate(['/private/onboarding'], {
      queryParams: { employeeId: this.state.item()!.id },
    });
  }

  onSaved(): void {
    this.state.editing.set(false);
    this.state.load();
  }

  formatDays(days: number): string {
    return this.localeService.formatNumber(days);
  }

  formatDay(day?: string | null, month?: 'short' | 'long'): string {
    return day ? this.localeService.formatDay(day, month) : '';
  }

  /** In the currency of the employee. The data does not say per which period. */
  formatSalary({
    salary,
    salaryCurrency,
  }: {
    salary?: number | null;
    salaryCurrency?: string | null;
  }): string {
    if (!salary) return '—';
    const digits = { minimumFractionDigits: 0, maximumFractionDigits: 2 };
    // Not everything typed as a currency is one
    return /^[A-Z]{3}$/.test(salaryCurrency ?? '')
      ? this.localeService.formatNumber(salary, {
          ...digits,
          style: 'currency',
          currency: salaryCurrency!,
        })
      : `${this.localeService.formatNumber(salary, digits)} ${salaryCurrency ?? ''}`.trim();
  }

  private delete(): void {
    const employee = this.state.item()!;
    this.dialogService
      .confirm({
        title: this.t('common.deleteConfirm.title'),
        message: this.t('employees.delete.confirmMessage', {
          name: this.fullName(),
        }),
        confirmText: this.t('common.delete'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean))
      .subscribe(() => {
        this.operationNotification.trackOperation({
          type: 'delete',
          employeeName: this.fullName(),
        });
        this.employeeFacade.deleteEmployee(employee.id);
      });
  }
}
