// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/leave/leave-list/leave-list.component.ts
import {
  Component,
  DestroyRef,
  OnInit,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { BehaviorSubject } from 'rxjs';
import { filter } from 'rxjs/operators';
import {
  BadgeVariant,
  BaseAsyncStateComponent,
  BaseBadgeComponent,
  BaseButtonComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  BaseTableComponent,
  PaginationConfig,
  SelectOption,
  TableAction,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DialogService } from '../../../Shared/services';
import { LocalList } from '../../../Shared/utils/local-list';
import { SaveState } from '../../../Shared/utils/save-state';
import { createTranslator } from '../../../Shared/utils/translator';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { LeaveService } from '@core/services/leave.service';
import { LocaleService } from '@core/services/locale.service';
import {
  LEAVE_STATUSES,
  LEAVE_TYPES,
  Holiday,
  LeaveBalance,
  LeaveRequest,
  LeaveStatus,
} from 'app/contracts/leave/leave.model';
import { getToday } from '../../contracts/contract-dates';
import { LeaveFormComponent } from '../leave-form/leave-form.component';
import { formatPeriod, getHolidayName, getHolidays } from '../leave-period';
import { STATUS_VARIANTS } from '../leave-status';

/**
 * Leave of the current user
 */
@Component({
  selector: 'app-leave-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    BaseAsyncStateComponent,
    BaseBadgeComponent,
    BaseButtonComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    BaseTableComponent,
    LeaveFormComponent,
    TranslatePipe,
  ],
  templateUrl: './leave-list.component.html',
  styleUrls: ['./leave-list.component.scss'],
})
export class LeaveListComponent implements OnInit {
  private leaveService = inject(LeaveService);
  private localeService = inject(LocaleService);
  private dialogService = inject(DialogService);
  private destroyRef = inject(DestroyRef);
  private t = createTranslator();
  private readonly state = new SaveState();

  view = signal<'list' | 'form'>('list');
  hasEmployee = signal(true);
  balances = signal<LeaveBalance[]>([]);
  holidays = signal<Holiday[]>([]);
  type = signal('');
  status = signal('');

  // One person has few requests: they are loaded at once
  list = new LocalList<LeaveRequest>(
    () => '',
    request =>
      (!this.type() || request.type === this.type()) &&
      (!this.status() || request.status === this.status())
  );
  page$ = toObservable(this.list.page);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  /** The next three that are not on a weekend */
  nextHolidays = computed(() =>
    getHolidays(getToday(), '9999-12-31', this.holidays())
      .slice(0, 3)
      .map(
        holiday =>
          `${getHolidayName(holiday, this.t)} (${this.localeService.formatDay(`${holiday.date}T00:00:00`)})`
      )
      .join(' · ')
  );

  emptyDescriptionKey = computed(() => {
    if (!this.hasEmployee()) return 'leave.notLinkedDescription';
    return this.list.all().length ? 'leave.noMatch' : 'leave.emptyDescription';
  });

  typeOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('leave.allTypes') },
    ...LEAVE_TYPES.map(value => ({
      value,
      label: this.t(`leave.types.${value}`),
    })),
  ]);
  statusOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('leave.anyStatus') },
    ...LEAVE_STATUSES.map(value => ({
      value,
      label: this.t(`leave.statuses.${value}`),
    })),
  ]);

  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'type',
      label: this.t('common.type'),
      width: '28%',
      type: 'custom',
      templateKey: 'name', // Matches ContentChild reference name
      sortable: true,
    },
    {
      key: 'startDate',
      label: this.t('leave.columns.period'),
      width: '27%',
      type: 'custom',
      templateKey: 'date',
      sortable: true,
    },
    {
      key: 'workingDays',
      label: this.t('leave.columns.workingDays'),
      width: '12%',
      type: 'number',
      sortable: true,
    },
    {
      key: 'status',
      label: this.t('common.status'),
      width: '14%',
      type: 'custom',
      templateKey: 'status',
      sortable: true,
    },
    {
      key: 'createdAt',
      label: this.t('leave.columns.requestedAt'),
      width: '19%',
      type: 'date',
      sortable: true,
    },
  ]);
  tableActions = computed<TableAction[]>(() => [
    {
      label: this.t('leave.withdraw'),
      icon: 'undo',
      variant: 'danger',
      visible: item => (item as LeaveRequest).status === 'Pending',
      onClick: item => this.onWithdraw(item as LeaveRequest),
    },
  ]);
  readonly tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false,
    showActions: true,
    striped: true,
    hoverable: true,
    serverSidePagination: true,
    actionsMenu: true,
  };
  readonly paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  ngOnInit(): void {
    this.load();
  }

  formatPeriod(request: LeaveRequest): string {
    return formatPeriod(request, this.localeService, this.t);
  }

  formatDays(days: number): string {
    return this.localeService.formatNumber(days);
  }

  getStatusVariant(status: LeaveStatus): BadgeVariant {
    return STATUS_VARIANTS[status];
  }

  filterBy(filterSignal: WritableSignal<string>, value: string): void {
    filterSignal.set(value ?? '');
    this.list.goToPage(1);
  }

  onRequest(): void {
    this.view.set('form');
  }

  onRequested(): void {
    this.view.set('list');
    this.load();
  }

  onRetryLoad = () => this.load();

  private load(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.leaveService
      .getMine()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ hasEmployee, requests, balances, holidays }) => {
          this.hasEmployee.set(hasEmployee);
          this.balances.set(balances);
          this.holidays.set(holidays);
          this.list.all.set(requests);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load leave');
          this.loading$.next(false);
        },
      });
  }

  private onWithdraw(request: LeaveRequest): void {
    const period = this.formatPeriod(request);
    this.dialogService
      .confirm({
        title: this.t('leave.withdraw'),
        message: this.t('leave.withdrawMessage', { period }),
        confirmText: this.t('leave.withdraw'),
        cancelText: this.t('common.cancel'),
        confirmVariant: 'danger',
        icon: 'undo',
      })
      .pipe(filter(Boolean), takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.state.save(
          this.leaveService.withdraw(request.id),
          period,
          () => this.load() // The days left change too
        )
      );
  }
}
