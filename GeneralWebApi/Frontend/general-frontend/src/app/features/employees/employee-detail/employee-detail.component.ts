// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/employees/employee-detail/employee-detail.component.ts
import {
  Component,
  OnDestroy,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subject, Subscription } from 'rxjs';
import {
  distinctUntilChanged,
  filter,
  pairwise,
  take,
  takeUntil,
  withLatestFrom,
} from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDropdownComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BaseModalComponent,
  DropdownItem,
} from '../../../Shared/components/base';
import {
  DialogService,
  OperationNotificationService,
} from '../../../Shared/services';
import { AuthService } from '@core/services/auth.service';
import { BreadcrumbService } from '@core/services/breadcrumb.service';
import { ContractService } from '@core/services/contract.service';
import { EmployeeService } from '@core/services/employee.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { EmployeeFacade } from '@store/employee/employee.facade';
import { Contract } from 'app/contracts/contracts/contract.model';
import { Employee } from 'app/contracts/employees/employee.model';
import {
  getContractStatusLabelKey,
  getContractStatusVariant,
  getContractTypeLabelKey,
} from '../../contracts/contract-status';
import { EmployeeEditComponent } from '../employee-edit/employee-edit.component';
import { EmployeeHierarchyComponent } from '../employee-hierarchy/employee-hierarchy.component';
import {
  getEmploymentTypeLabelKey,
  getStatusLabelKey,
  getStatusVariant,
} from '../employee-status';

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
    BaseModalComponent,
    EmployeeEditComponent,
    EmployeeHierarchyComponent,
    TranslatePipe,
  ],
  templateUrl: './employee-detail.component.html',
  styleUrls: ['./employee-detail.component.scss'],
})
export class EmployeeDetailComponent implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private employeeFacade = inject(EmployeeFacade);
  private employeeService = inject(EmployeeService);
  private contractService = inject(ContractService);
  private dialogService = inject(DialogService);
  private operationNotification = inject(OperationNotificationService);
  private breadcrumbService = inject(BreadcrumbService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;
  private language = signal(''); // Texts and dates follow the language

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

  employee = signal<Employee | null>(null);
  error = signal<string | null>(null);
  contracts = signal<Contract[] | null>(null);
  contractsFailed = signal(false);
  editing = signal(false);
  showHierarchy = signal(false);

  fullName = computed(() => {
    const employee = this.employee();
    return employee ? `${employee.firstName} ${employee.lastName}` : '';
  });

  job = computed(() =>
    [this.employee()?.position, this.employee()?.department]
      .filter(Boolean)
      .join(' · ')
  );

  address = computed(() => {
    const address = this.employee()?.address;
    return [
      address?.street,
      [address?.zipCode, address?.city].filter(Boolean).join(' '),
      address?.country,
    ]
      .filter(Boolean)
      .join(', ');
  });

  menuItems = computed<DropdownItem[]>(() => {
    this.language();
    return [
      {
        label: this.translationService.translate('common.delete'),
        icon: 'delete',
        danger: true,
        onClick: () => this.delete(),
      },
    ];
  });

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() =>
        this.language.set(this.localeService.getCurrentLanguage())
      );

    this.employeeFacade.clearError(); // An error of the list is not one of this page
    this.operationNotification.setup({
      error$: this.employeeFacade.error$,
      operationInProgress$: this.employeeFacade.operationInProgress$,
      destroy$: this.destroy$,
      autoShowLoading: true,
    });
    this.leaveAfterDelete();

    this.route.params.pipe(takeUntil(this.destroy$)).subscribe(() => {
      this.employee.set(null);
      this.editing.set(false);
      this.showHierarchy.set(false);
      this.breadcrumbService.pageName.set('');
      this.load();
    });
  }

  ngOnDestroy(): void {
    this.breadcrumbService.pageName.set('');
    this.destroy$.next();
    this.destroy$.complete();
    this.loadRequest?.unsubscribe();
  }

  load(): void {
    const id: string = this.route.snapshot.params['id'];
    this.error.set(null);
    this.contracts.set(null);
    this.contractsFailed.set(false);
    this.loadRequest?.unsubscribe();
    this.loadRequest = new Subscription();
    this.loadRequest.add(
      this.employeeService.getEmployeeById(id).subscribe({
        next: employee => {
          this.employee.set(employee);
          this.breadcrumbService.pageName.set(this.fullName());
        },
        error: error => {
          this.employee.set(null);
          this.error.set(error.message || 'Failed to load employee');
        },
      })
    );
    this.loadRequest.add(
      this.contractService.getContractsByEmployee(Number(id)).subscribe({
        next: contracts =>
          this.contracts.set(
            [...contracts].sort((a, b) =>
              b.startDate.localeCompare(a.startDate)
            )
          ),
        error: () => this.contractsFailed.set(true),
      })
    );
  }

  formatDay(day?: string | null, month?: 'short' | 'long'): string {
    this.language();
    return day ? this.localeService.formatDay(day, month) : '';
  }

  /** In the currency of the employee. The data does not say per which period. */
  formatSalary({ salary, salaryCurrency }: Employee): string {
    if (!salary) return '—';
    const digits = { minimumFractionDigits: 0, maximumFractionDigits: 2 };
    // Not everything typed as a currency is one
    return /^[A-Z]{3}$/.test(salaryCurrency ?? '')
      ? this.localeService.formatNumber(salary, {
          ...digits,
          style: 'currency',
          currency: salaryCurrency,
        })
      : `${this.localeService.formatNumber(salary, digits)} ${salaryCurrency ?? ''}`.trim();
  }

  private delete(): void {
    const employee = this.employee()!;
    this.dialogService
      .confirm({
        title: this.translationService.translate('common.deleteConfirm.title'),
        message: this.translationService.translate(
          'employees.delete.confirmMessage',
          { name: this.fullName() }
        ),
        confirmText: this.translationService.translate('common.delete'),
        cancelText: this.translationService.translate('common.cancel'),
        confirmVariant: 'danger',
        icon: 'warning',
      })
      .pipe(take(1), filter(Boolean), takeUntil(this.destroy$))
      .subscribe(() => {
        this.operationNotification.trackOperation({
          type: 'delete',
          employeeName: this.fullName(),
        });
        this.employeeFacade.deleteEmployee(employee.id);
      });
  }

  private leaveAfterDelete(): void {
    this.employeeFacade.operationInProgress$
      .pipe(
        pairwise(),
        filter(
          ([before, now]) =>
            before.loading && before.operation === 'delete' && !now.loading
        ),
        withLatestFrom(this.employeeFacade.error$),
        filter(([, error]) => !error),
        takeUntil(this.destroy$)
      )
      .subscribe(() =>
        this.router.navigate(['/private/employees'], { replaceUrl: true })
      );
  }
}
