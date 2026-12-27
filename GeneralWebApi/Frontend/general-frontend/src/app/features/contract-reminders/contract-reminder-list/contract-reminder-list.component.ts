// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-reminders/contract-reminder-list/contract-reminder-list.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { BehaviorSubject, forkJoin } from 'rxjs';
import { filter, finalize, first, switchMap, tap } from 'rxjs/operators';
import {
  BaseAsyncStateComponent,
  BaseAvatarComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseTableComponent,
  BaseTabsComponent,
  PaginationConfig,
  TabItem,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DialogService, NotificationService } from '../../../Shared/services';
import { getInitials } from '../../../Shared/utils/initials';
import { LocalList } from '../../../Shared/utils/local-list';
import { createTranslator } from '../../../Shared/utils/translator';
import { ContractService } from '@core/services/contract.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import {
  Contract,
  ContractTermIssue,
} from 'app/contracts/contracts/contract.model';
import { getDaysBetween, getToday } from '../../contracts/contract-dates';
import { getContractTypeLabelKey } from '../../contracts/contract-status';
import {
  createIssueText,
  toHtmlList,
} from '../../contracts/contract-term-issues';

interface EndingContract extends Contract {
  /** Negative when the contract has ended */
  daysLeft: number;
}

const PERIODS = [30, 60, 90];
const EXPIRED = 'expired';

@Component({
  selector: 'app-contract-reminder-list',
  standalone: true,
  imports: [
    CommonModule,
    BaseAsyncStateComponent,
    BaseAvatarComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseTableComponent,
    BaseTabsComponent,
    TranslatePipe,
  ],
  templateUrl: './contract-reminder-list.component.html',
  styleUrls: ['./contract-reminder-list.component.scss'],
})
export class ContractReminderListComponent {
  private contractService = inject(ContractService);
  private dialogService = inject(DialogService);
  private notificationService = inject(NotificationService);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();
  private getIssueText = createIssueText();

  readonly getInitials = (name?: string | null) => getInitials(name ?? '');
  readonly getTypeLabelKey = getContractTypeLabelKey;

  // All contracts of the longest period are loaded at once, so the tabs only
  // choose what is shown
  contracts = signal<EndingContract[] | null>(null);
  period = signal('30');
  list = new LocalList<EndingContract>(
    contract => contract.employeeName ?? '',
    contract => this.isInPeriod(contract, this.period())
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);
  renewing = signal(false);

  tabs = computed<TabItem[]>(() =>
    [...PERIODS.map(String), EXPIRED].map(id => ({
      id,
      label:
        id === EXPIRED
          ? this.t('contractReminders.expiredTab')
          : this.t('contractReminders.days', { count: id }),
      badge: this.contracts()?.filter(contract => this.isInPeriod(contract, id))
        .length,
    }))
  );

  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: false, // Renew is a column of its own
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };
  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'employeeName',
      label: this.t('contracts.columns.employee'),
      width: '34%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
      sortable: true,
    },
    {
      key: 'contractType',
      label: this.t('common.type'),
      width: '20%',
      type: 'custom',
      templateKey: 'type',
      sortable: true,
    },
    {
      key: 'endDate',
      label: this.t('contracts.columns.endDate'),
      width: '17%',
      type: 'date',
      sortable: true,
    },
    {
      key: 'daysLeft',
      label: this.t('contractReminders.remaining'),
      width: '15%',
      type: 'custom',
      templateKey: 'date',
      sortable: true,
    },
    {
      key: 'actions',
      label: '',
      width: '14%',
      align: 'right',
      type: 'custom',
      templateKey: 'actions',
    },
  ]);

  constructor() {
    this.list.sort({ column: 'daysLeft', direction: 'asc' });
    this.loadContracts();
  }

  loadContracts(): void {
    this.loading$.next(true);
    this.error$.next(null);
    forkJoin([
      this.contractService.getExpiringContracts(Math.max(...PERIODS)),
      this.contractService.getExpiredContracts(),
    ])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ([expiring, expired]) => {
          const today = getToday();
          // A contract that ended today can be in both lists
          const unique = new Map(
            [...expiring, ...expired]
              .filter(contract => contract.endDate)
              .map(contract => [
                contract.id,
                {
                  ...contract,
                  daysLeft: getDaysBetween(today, contract.endDate!),
                },
              ])
          );
          this.contracts.set([...unique.values()]);
          this.list.all.set([...unique.values()]);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(
            error.message || this.t('contractReminders.loadingFailed')
          );
          this.loading$.next(false);
        },
      });
  }

  onPeriodChange(period: string): void {
    this.period.set(period);
    this.list.goToPage(1);
  }

  getRemaining(days: number): string {
    if (days === 0) return this.t('contractReminders.status.today');
    if (days === 1) return this.t('contractReminders.status.tomorrow');
    if (days === -1) return this.t('contractReminders.status.yesterday');
    return days > 0
      ? this.t('contractReminders.days', { count: days })
      : this.t('contractReminders.status.daysAgo', { count: -days });
  }

  /** The law can be against another year, so that is checked first */
  onRenew(contract: EndingContract): void {
    this.renewing.set(true);
    this.contractService
      .checkContract(contract.id, true)
      .pipe(
        finalize(() => this.renewing.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: issues => {
          const errors = issues.filter(({ isError }) => isError);
          if (errors.length) this.showErrors(contract, errors);
          else this.confirmRenewal(contract, issues);
        },
        error: error =>
          this.notificationService.error(
            this.t('contractReminders.renew.failed'),
            error.message,
            { duration: 5000 }
          ),
      });
  }

  private showErrors(
    contract: EndingContract,
    errors: ContractTermIssue[]
  ): void {
    this.dialogService
      .confirm({
        title: this.t('contractReminders.renew.failed'),
        message: toHtmlList(errors.map(this.getIssueText)),
        confirmText: this.t('contractReminders.renew.openContract'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
        icon: 'warning',
      })
      .pipe(first(), filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.onRowClick(contract));
  }

  private confirmRenewal(
    contract: EndingContract,
    issues: ContractTermIssue[]
  ): void {
    const name = contract.employeeName || `#${contract.employeeId}`;
    this.dialogService
      .confirm({
        title: this.t('contractReminders.renew.confirmTitle'),
        message:
          this.t('contractReminders.renew.confirmMessage', { name }) +
          (issues.length ? toHtmlList(issues.map(this.getIssueText)) : ''),
        confirmText: this.t('contractReminders.actions.renew'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'primary',
        icon: 'autorenew',
      })
      .pipe(
        first(),
        filter(Boolean),
        tap(() => this.renewing.set(true)),
        switchMap(() => this.contractService.renewContract(contract.id)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => {
          this.renewing.set(false);
          this.notificationService.success(
            this.t('contractReminders.renew.successTitle'),
            name,
            { duration: 3000 }
          );
          this.loadContracts();
        },
        error: error => {
          this.renewing.set(false);
          this.notificationService.error(
            this.t('contractReminders.renew.failed'),
            error.message || name,
            { duration: 5000 }
          );
        },
      });
  }

  onRowClick = (item: unknown) =>
    this.router.navigate(['/private/contracts', (item as Contract).id]);
  onRetryLoad = () => this.loadContracts();

  private isInPeriod({ daysLeft }: EndingContract, period: string): boolean {
    return period === EXPIRED
      ? daysLeft < 0
      : daysLeft >= 0 && daysLeft <= Number(period);
  }
}
