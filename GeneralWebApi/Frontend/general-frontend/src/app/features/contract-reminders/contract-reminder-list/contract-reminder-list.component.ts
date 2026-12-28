// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/contract-reminders/contract-reminder-list/contract-reminder-list.component.ts
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { BehaviorSubject, Subscription, forkJoin, of } from 'rxjs';
import { filter, finalize, first, map, switchMap, tap } from 'rxjs/operators';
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
  private loadRequest?: Subscription;

  readonly getInitials = (name?: string | null) => getInitials(name ?? '');
  readonly getTypeLabelKey = getContractTypeLabelKey;

  // All contracts of the longest period are loaded at once, so their tabs only
  // choose what is shown. The expired ones become more every year: the API
  // sorts and pages them.
  contracts = signal<EndingContract[] | null>(null);
  expired = signal<EndingContract[]>([]);
  expiredTotal = signal(0);
  expiredPage = signal(1);
  period = signal('30');
  list = new LocalList<EndingContract>(
    contract => contract.employeeName ?? '',
    contract => this.isInPeriod(contract, this.period())
  );
  isExpired = computed(() => this.period() === EXPIRED);
  rows = computed(() => (this.isExpired() ? this.expired() : this.list.page()));
  rows$ = toObservable(this.rows);
  totalItems = computed(() =>
    this.isExpired() ? this.expiredTotal() : this.list.totalItems()
  );
  currentPage = computed(() =>
    this.isExpired() ? this.expiredPage() : this.list.currentPage()
  );
  totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.list.pageSize()))
  );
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
      badge:
        this.contracts() && id === EXPIRED
          ? this.expiredTotal()
          : this.contracts()?.filter(contract => this.isInPeriod(contract, id))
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
    this.load(true);
  }

  /**
   * A page of the expired contracts, and those that end soon if they are not
   * there or have changed
   */
  private load(refresh = false): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe(); // Only the latest page counts
    const loaded = refresh ? null : this.contracts();
    this.loadRequest = forkJoin([
      loaded
        ? of(loaded)
        : this.contractService
            .getExpiringContracts(Math.max(...PERIODS))
            .pipe(map(withDaysLeft)),
      this.contractService.getExpiredContracts({
        pageNumber: this.expiredPage(),
        pageSize: this.list.pageSize(),
        sortBy: this.getExpiredSortKey(),
        sortDescending: this.list.sortDirection() === 'desc',
      }),
    ])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ([expiring, expired]) => {
          this.contracts.set(expiring);
          this.list.all.set(expiring);
          this.expiredTotal.set(expired.totalCount);
          const lastPage = Math.max(
            1,
            Math.ceil(expired.totalCount / this.list.pageSize())
          );
          if (this.expiredPage() > lastPage) {
            this.expiredPage.set(lastPage); // The last page is empty now
            this.load();
            return;
          }
          this.expired.set(withDaysLeft(expired.items));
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
    this.showFirstPage();
  }

  onSort(event: { column: string; direction: 'asc' | 'desc' }): void {
    this.list.sort(event);
    this.showFirstPage();
  }

  onPageSizeChange(pageSize: number): void {
    this.list.setPageSize(pageSize);
    this.showFirstPage();
  }

  onPageChange(page: number): void {
    if (this.isExpired()) {
      this.expiredPage.set(page);
      this.load();
    } else {
      this.list.goToPage(page);
    }
  }

  private showFirstPage(): void {
    this.list.goToPage(1);
    this.expiredPage.set(1);
    if (this.isExpired()) this.load();
  }

  /** The days left follow the end date */
  private getExpiredSortKey(): string {
    const column = this.list.sortColumn();
    return column === 'daysLeft' ? 'endDate' : column;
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
    return daysLeft >= 0 && daysLeft <= Number(period);
  }
}

function withDaysLeft(contracts: Contract[]): EndingContract[] {
  const today = getToday();
  return contracts
    .filter(contract => contract.endDate)
    .map(contract => ({
      ...contract,
      daysLeft: getDaysBetween(today, contract.endDate!),
    }));
}
