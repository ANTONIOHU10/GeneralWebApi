// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-reminders/contract-reminder-list/contract-reminder-list.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  computed,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { BehaviorSubject, forkJoin, of, Subject } from 'rxjs';
import {
  first,
  catchError,
  filter,
  takeUntil,
  distinctUntilChanged,
} from 'rxjs/operators';
import {
  BasePrivatePageContainerComponent,
  BaseAsyncStateComponent,
  BaseTableComponent,
  BaseCardComponent,
  BaseBadgeComponent,
  BaseFilterContainerComponent,
  type BaseFilterField,
  TableColumn,
  TableAction,
  BadgeVariant,
} from '../../../Shared/components/base';
import { NotificationService, DialogService } from '../../../Shared/services';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { Contract } from 'app/contracts/contracts/contract.model';
import { ContractDetailComponent } from '../../contracts/contract-detail/contract-detail.component';
import { ContractService } from '../../../core/services/contract.service';
import { TableConfig } from '../../../Shared/components/base';

interface ContractReminder extends Contract {
  daysUntilExpiry: number;
  isExpired: boolean;
}

@Component({
  selector: 'app-contract-reminder-list',
  standalone: true,
  imports: [
    CommonModule,
    BasePrivatePageContainerComponent,
    BaseAsyncStateComponent,
    BaseTableComponent,
    BaseCardComponent,
    BaseBadgeComponent,
    BaseFilterContainerComponent,
    ContractDetailComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-reminder-list.component.html',
  styleUrls: ['./contract-reminder-list.component.scss'],
})
export class ContractReminderListComponent implements OnInit, OnDestroy {
  private notificationService = inject(NotificationService);
  private dialogService = inject(DialogService);
  private contractService = inject(ContractService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  reminders = signal<ContractReminder[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  remindersData$ = new BehaviorSubject<ContractReminder[] | null>(null);
  filterDays = signal<number>(30);
  error$ = new BehaviorSubject<string | null>(null);

  // Filter configuration
  reminderFilterFields: BaseFilterField[] = [];
  reminderFilterValue: Record<string, unknown> = { days: 30 };

  selectedContract: Contract | null = null;
  isDetailModalOpen = false;

  // Computed statistics
  expiredCount = computed(
    () => this.reminders().filter(r => r.isExpired).length
  );
  urgentCount = computed(
    () =>
      this.reminders().filter(r => !r.isExpired && r.daysUntilExpiry <= 7)
        .length
  );
  warningCount = computed(
    () =>
      this.reminders().filter(
        r => !r.isExpired && r.daysUntilExpiry > 7 && r.daysUntilExpiry <= 30
      ).length
  );
  infoCount = computed(
    () =>
      this.reminders().filter(r => !r.isExpired && r.daysUntilExpiry > 30)
        .length
  );

  tableColumns: TableColumn[] = [];
  tableActions: TableAction[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: true,
    showPagination: true,
    showSearch: false,
    showActions: true,
    striped: true,
    hoverable: true,
    bordered: false,
    size: 'medium',
    loading: false,
    emptyMessage: '',
    serverSidePagination: true,
  };

  totalPages$ = new BehaviorSubject<number>(1);
  currentPage$ = new BehaviorSubject<number>(1);
  pageSize$ = new BehaviorSubject<number>(5);

  /**
   * Initialize table config with translations
   */
  private initializeTableConfig(): void {
    this.tableColumns = [
      {
        key: 'employeeName',
        label: this.translationService.translate(
          'contractReminders.columns.employee'
        ),
        sortable: true,
        width: '150px',
      },
      {
        key: 'contractType',
        label: this.translationService.translate(
          'contractReminders.columns.type'
        ),
        sortable: true,
        width: '120px',
      },
      {
        key: 'endDate',
        label: this.translationService.translate(
          'contractReminders.columns.endDate'
        ),
        sortable: true,
        type: 'date',
        width: '120px',
      },
      {
        key: 'daysUntilExpiry',
        label: this.translationService.translate(
          'contractReminders.columns.daysLeft'
        ),
        sortable: true,
        type: 'number',
        width: '120px',
      },
      {
        key: 'status',
        label: this.translationService.translate('common.status'),
        sortable: true,
        width: '100px',
      },
    ];

    this.tableActions = [
      {
        label: this.translationService.translate('common.view'),
        icon: 'visibility',
        variant: 'ghost',
        showLabel: false,
        onClick: item => this.onView(item as ContractReminder),
      },
      {
        label: this.translationService.translate(
          'contractReminders.actions.renew'
        ),
        icon: 'refresh',
        variant: 'primary',
        showLabel: false,
        onClick: item => this.onRenew(item as ContractReminder),
      },
    ];
  }

  ngOnInit(): void {
    // Wait for translations to load before initializing table config
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.initializeTableConfig();
        this.initializeReminderFilter();
        this.loadReminders();
      });
  }

  /**
   * Initialize filter field configuration
   */
  private initializeReminderFilter(): void {
    this.reminderFilterFields = [
      {
        key: 'days',
        type: 'select',
        label: this.translationService.translate(
          'contractReminders.filterLabel'
        ),
        options: [
          {
            value: '7',
            label: this.translationService.translate(
              'contractReminders.filterOptions.7days'
            ),
          },
          {
            value: '30',
            label: this.translationService.translate(
              'contractReminders.filterOptions.30days'
            ),
          },
          {
            value: '60',
            label: this.translationService.translate(
              'contractReminders.filterOptions.60days'
            ),
          },
          {
            value: '90',
            label: this.translationService.translate(
              'contractReminders.filterOptions.90days'
            ),
          },
        ],
      },
    ];
    this.reminderFilterValue = { days: this.filterDays().toString() };
  }

  /**
   * Handle filter change from base filter container
   */
  onReminderFilterChange(value: Record<string, unknown>): void {
    const days = parseInt(String(value['days'] || '30'), 10) || 30;
    this.reminderFilterValue = { days: days.toString() };
    this.filterDays.set(days);
    this.currentPage$.next(1);
    this.loadReminders();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  loadReminders(): void {
    this.loading$.next(true);
    this.error$.next(null);

    // Load both expiring and expired contracts
    forkJoin({
      expiring: this.contractService.getExpiringContracts(this.filterDays()),
      expired: this.contractService.getExpiredContracts(),
    })
      .pipe(
        first(),
        catchError(err => {
          this.loading$.next(false);
          this.error$.next(
            err.message ||
              this.translationService.translate(
                'contractReminders.loadingFailed'
              )
          );
          this.notificationService.error(
            this.translationService.translate('common.error'),
            err.message ||
              this.translationService.translate(
                'contractReminders.loadingFailed'
              ),
            { duration: 5000 }
          );
          return of({ expiring: [], expired: [] });
        })
      )
      .subscribe(({ expiring, expired }) => {
        const today = new Date();
        today.setHours(0, 0, 0, 0);

        // Process expiring contracts
        const processedExpiring = expiring
          .filter(c => c.endDate)
          .map(c => {
            const endDate = new Date(c.endDate!);
            endDate.setHours(0, 0, 0, 0);
            const days = Math.ceil(
              (endDate.getTime() - today.getTime()) / (1000 * 60 * 60 * 24)
            );
            return { ...c, daysUntilExpiry: days, isExpired: false };
          });

        // Process expired contracts
        const processedExpired = expired
          .filter(c => c.endDate)
          .map(c => {
            const endDate = new Date(c.endDate!);
            endDate.setHours(0, 0, 0, 0);
            const days = Math.ceil(
              (endDate.getTime() - today.getTime()) / (1000 * 60 * 60 * 24)
            );
            return { ...c, daysUntilExpiry: days, isExpired: true };
          });

        // Combine and sort
        const allReminders = [...processedExpiring, ...processedExpired].sort(
          (a, b) => a.daysUntilExpiry - b.daysUntilExpiry
        );

        this.reminders.set(allReminders);
        const totalItems = allReminders.length;
        const pageSize = this.pageSize$.value;
        const totalPages = Math.max(1, Math.ceil(totalItems / pageSize));
        const currentPage = Math.min(this.currentPage$.value, totalPages);
        const startIndex = (currentPage - 1) * pageSize;
        const pageData = allReminders.slice(startIndex, startIndex + pageSize);
        this.totalPages$.next(totalPages);
        this.currentPage$.next(currentPage);
        this.remindersData$.next(pageData);
        this.loading$.next(false);
      });
  }

  onFilterChange(days: number): void {
    this.filterDays.set(days);
    this.reminderFilterValue = { days: days.toString() };
    this.currentPage$.next(1);
    this.loadReminders();
  }

  getBadgeVariant(reminder: ContractReminder): BadgeVariant {
    if (reminder.isExpired) return 'danger';
    if (reminder.daysUntilExpiry <= 7) return 'danger';
    if (reminder.daysUntilExpiry <= 30) return 'warning';
    return 'info';
  }

  getStatusText(reminder: ContractReminder): string {
    if (reminder.isExpired)
      return this.translationService.translate(
        'contractReminders.status.expired'
      );
    if (reminder.daysUntilExpiry === 0)
      return this.translationService.translate(
        'contractReminders.status.today'
      );
    if (reminder.daysUntilExpiry === 1)
      return this.translationService.translate(
        'contractReminders.status.tomorrow'
      );
    return this.translationService.translate(
      'contractReminders.status.daysLeft',
      { count: reminder.daysUntilExpiry }
    );
  }

  onView(reminder: ContractReminder): void {
    this.selectedContract = reminder;
    this.isDetailModalOpen = true;
  }

  onRenew(reminder: ContractReminder): void {
    const employeeName = reminder.employeeName || 'N/A';
    this.dialogService
      .confirm({
        title: this.translationService.translate(
          'contractReminders.renew.confirmTitle'
        ),
        message: this.translationService.translate(
          'contractReminders.renew.confirmMessage',
          { name: employeeName }
        ),
        confirmText: this.translationService.translate(
          'contractReminders.actions.renew'
        ),
        cancelText: this.translationService.translate('common.cancel'),
        confirmVariant: 'primary',
        icon: 'refresh',
      })
      .pipe(
        first(),
        filter(c => c)
      )
      .subscribe(() => {
        this.loading$.next(true);
        this.contractService
          .renewContract(reminder.id)
          .pipe(
            first(),
            catchError(err => {
              this.loading$.next(false);
              this.notificationService.error(
                this.translationService.translate('common.error'),
                err.message ||
                  this.translationService.translate(
                    'contractReminders.renew.failed'
                  ),
                { duration: 5000 }
              );
              return of(null);
            })
          )
          .subscribe(result => {
            if (!result) {
              return;
            }

            this.notificationService.success(
              this.translationService.translate(
                'contractReminders.renew.successTitle'
              ),
              this.translationService.translate(
                'contractReminders.renew.successMessage',
                { name: employeeName }
              ),
              { duration: 3000 }
            );

            this.loadReminders();
          });
      });
  }

  onRowClick = (item: unknown) => this.onView(item as ContractReminder);
  onRetryLoad = () => this.loadReminders();
  onContractUpdated = () => this.loadReminders();
  onCloseDetailModal = () => {
    this.isDetailModalOpen = false;
    this.selectedContract = null;
  };

  onTablePageChange(page: number): void {
    this.currentPage$.next(page);
    this.loadReminders();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize$.next(pageSize);
    this.currentPage$.next(1);
    this.loadReminders();
  }
}
