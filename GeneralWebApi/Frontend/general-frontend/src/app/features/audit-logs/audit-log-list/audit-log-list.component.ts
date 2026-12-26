// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/audit-logs/audit-log-list/audit-log-list.component.ts
import {
  Component,
  DestroyRef,
  WritableSignal,
  computed,
  inject,
  signal,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { BehaviorSubject, Subscription } from 'rxjs';
import {
  BaseAsyncStateComponent,
  BaseBadgeComponent,
  BaseDatepickerComponent,
  BasePaginationComponent,
  BasePrivatePageContainerComponent,
  BaseSearchComponent,
  BaseSelectComponent,
  BaseTableComponent,
  PaginationConfig,
  SearchConfig,
  SelectOption,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';
import { DetailPanel } from '../../../Shared/utils/detail-panel';
import { createTranslator } from '../../../Shared/utils/translator';
import {
  AuditLogSearch,
  AuditLogService,
  BackendAuditLog,
} from '@core/services/audit-log.service';
import { LocaleService } from '@core/services/locale.service';
import { asUtc } from '@core/utils/date.util';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { addDays, getToday } from '../../contracts/contract-dates';
import { AuditLogDetailComponent } from '../audit-log-detail/audit-log-detail.component';
import {
  MODULES,
  SEVERITIES,
  getEventDetails,
  getEventText,
  getIpAddress,
  getModuleText,
  getSeverityText,
  getSeverityVariant,
} from '../audit-log-text';

@Component({
  selector: 'app-audit-log-list',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    AuditLogDetailComponent,
    BaseAsyncStateComponent,
    BaseBadgeComponent,
    BaseDatepickerComponent,
    BasePaginationComponent,
    BasePrivatePageContainerComponent,
    BaseSearchComponent,
    BaseSelectComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './audit-log-list.component.html',
  styleUrls: ['./audit-log-list.component.scss'],
})
export class AuditLogListComponent {
  private auditLogService = inject(AuditLogService);
  private localeService = inject(LocaleService);
  private destroyRef = inject(DestroyRef);
  private loadRequest?: Subscription;
  readonly t = createTranslator();

  readonly getEventText = getEventText;
  readonly getEventDetails = getEventDetails;
  readonly getModuleText = getModuleText;
  readonly getSeverityText = getSeverityText;
  readonly getSeverityVariant = getSeverityVariant;
  readonly getIpAddress = getIpAddress;

  logs$ = new BehaviorSubject<BackendAuditLog[]>([]);
  loading$ = new BehaviorSubject<boolean>(false);
  error$ = new BehaviorSubject<string | null>(null);

  // From the URL (?logId=5), so links and the back button work
  readonly panel = new DetailPanel('logId');

  // Filters
  searchTerm = signal('');
  severity = signal('');
  module = signal('');
  period = signal('7'); // Days, 'custom', or empty for all
  from = signal('');
  to = signal('');

  // Pagination, done by the API. The latest entries always come first.
  totalItems = signal(0);
  currentPage = signal(1);
  pageSize = signal(10);
  totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalItems() / this.pageSize()))
  );
  paginationConfig: PaginationConfig = {
    compact: true,
    pageSizeOptions: [10, 20, 50],
  };

  searchConfig = computed<SearchConfig>(() => ({
    placeholder: this.t('auditLogs.searchPlaceholder'),
    debounceTime: 300,
    minLength: 1,
    showClearButton: true,
    showSearchButton: true,
  }));
  severityOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('auditLogs.anySeverity') },
    ...SEVERITIES.map(value => ({
      value,
      label: getSeverityText(this.t, value),
    })),
  ]);
  moduleOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.t('auditLogs.allModules') },
    ...MODULES.map(value => ({ value, label: getModuleText(this.t, value) })),
  ]);
  periodOptions = computed<SelectOption[]>(() => [
    ...['7', '30'].map(value => ({
      value,
      label: this.t('auditLogs.lastDays', { count: value }),
    })),
    { value: '', label: this.t('auditLogs.anyTime') },
    { value: 'custom', label: this.t('auditLogs.customPeriod') },
  ]);

  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false, // The page has its own pagination
    showPagination: false,
    showSearch: false, // The filter bar has the search
    showActions: false, // An entry can only be opened, with a click on the row
    striped: true,
    hoverable: true,
    serverSidePagination: true,
  };
  tableColumns = computed<TableColumn[]>(() => [
    {
      key: 'createdAt',
      label: this.t('common.time'),
      width: '16%',
      type: 'custom',
      templateKey: 'date', // Matches ContentChild reference name
    },
    {
      key: 'event',
      label: this.t('auditLogs.event'),
      width: '32%',
      type: 'custom',
      templateKey: 'name',
    },
    { key: 'userName', label: this.t('auditLogs.user'), width: '13%' },
    {
      key: 'category',
      label: this.t('auditLogs.module'),
      width: '15%',
      type: 'custom',
      templateKey: 'type',
    },
    {
      key: 'severity',
      label: this.t('auditLogs.severity'),
      width: '12%',
      type: 'custom',
      templateKey: 'status',
    },
    {
      key: 'ipAddress',
      label: this.t('auditLogs.ipAddress'),
      width: '12%',
      type: 'custom',
      templateKey: 'level',
    },
  ]);

  constructor() {
    this.loadLogs();
  }

  loadLogs(): void {
    this.loading$.next(true);
    this.error$.next(null);
    this.loadRequest?.unsubscribe(); // Only the latest filters count
    this.loadRequest = this.auditLogService
      .getAuditLogs({
        pageNumber: this.currentPage(),
        pageSize: this.pageSize(),
        searchTerm: this.searchTerm().trim() || undefined,
        severity: this.severity() || undefined,
        category: this.module() || undefined,
        ...this.getPeriod(),
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ items, totalCount }) => {
          this.totalItems.set(totalCount);
          this.logs$.next(items);
          this.loading$.next(false);
        },
        error: error => {
          this.error$.next(error.message || 'Failed to load audit logs');
          this.loading$.next(false);
        },
      });
  }

  filterBy(filter: WritableSignal<string>, value: string): void {
    filter.set(value ?? '');
    this.loadFirstPage();
  }

  onPageChange(page: number): void {
    this.currentPage.set(page);
    this.loadLogs();
  }

  onPageSizeChange(pageSize: number): void {
    this.pageSize.set(pageSize);
    this.loadFirstPage();
  }

  formatTime(log: BackendAuditLog): string {
    return this.localeService.formatDateTime(asUtc(log.createdAt));
  }

  onRowClick = (item: unknown) =>
    this.panel.open(String((item as BackendAuditLog).id));
  onRetryLoad = () => this.loadLogs();

  private loadFirstPage(): void {
    this.currentPage.set(1);
    this.loadLogs();
  }

  /** Whole days where the user is. The API compares in UTC. */
  private getPeriod(): Pick<AuditLogSearch, 'startDate' | 'endDate'> {
    const startOf = (day: string) => new Date(`${day}T00:00:00`).toISOString();
    const period = this.period();
    if (period === 'custom') {
      return {
        startDate: this.from() ? startOf(this.from()) : undefined,
        endDate: this.to() ? startOf(addDays(this.to(), 1)) : undefined,
      };
    }
    return period
      ? { startDate: startOf(addDays(getToday(), 1 - Number(period))) }
      : {};
  }
}
