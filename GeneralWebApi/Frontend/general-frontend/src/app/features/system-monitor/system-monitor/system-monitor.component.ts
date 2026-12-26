// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/system-monitor/system-monitor/system-monitor.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  computed,
  inject,
  signal,
} from '@angular/core';
import { interval, Observable, Subject, Subscription } from 'rxjs';
import {
  distinctUntilChanged,
  filter,
  finalize,
  switchMap,
  takeUntil,
} from 'rxjs/operators';
import {
  CacheHealth,
  DatabaseHealth,
  HealthCheckService,
  HealthDetails,
  MessagingHealth,
  SystemHealth,
} from '@core/services/health-check.service';
import { AuthService } from '@core/services/auth.service';
import { LocaleService } from '@core/services/locale.service';
import { TokenService } from '@core/services/token.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { NotificationService } from '../../../Shared/services';
import {
  BadgeVariant,
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseTableComponent,
  TableColumn,
  TableConfig,
} from '../../../Shared/components/base';

type Services = Pick<
  SystemHealth['services'],
  'database' | 'cache' | 'messaging'
>;
type ServiceId = keyof Services;

interface ServiceRow {
  id: ServiceId;
  name: string;
  technology: string;
  status: string;
  variant: BadgeVariant;
  responseTime: string;
  address?: string;
  problem: string; // Empty: healthy or not in use
}

interface DetailRow {
  labelKey: string;
  value: string;
}

const REFRESH_INTERVAL = 30000;

@Component({
  selector: 'app-system-monitor',
  standalone: true,
  imports: [
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseTableComponent,
    TranslatePipe,
  ],
  templateUrl: './system-monitor.component.html',
  styleUrls: ['./system-monitor.component.scss'],
})
export class SystemMonitorComponent implements OnInit, OnDestroy {
  private healthCheckService = inject(HealthCheckService);
  private localeService = inject(LocaleService);
  private notificationService = inject(NotificationService);
  private tokenService = inject(TokenService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private healthRequest?: Subscription;
  private detailsRequest?: Subscription;
  private language = signal(''); // Texts and dates follow the language

  // Only these roles may check a single service and see the addresses
  readonly canManage = inject(AuthService)
    .getRolesFromToken()
    .some(role => role === 'Admin' || role === 'Manager');

  services = signal<Services | null>(null);
  private details = signal<HealthDetails | null | undefined>(undefined); // Null: could not be loaded
  error = signal<string | null>(null);
  loading = signal(false);
  refreshing = signal<ServiceId | null>(null);
  private checkedAt = signal('');

  tableColumns: TableColumn[] = [];
  tableConfig: TableConfig = {
    showHeader: true,
    showFooter: false,
    showPagination: false,
    showSearch: false,
    showActions: false,
  };

  rows = computed<ServiceRow[]>(() => {
    this.language();
    const services = this.services();
    if (!services) return [];

    const { database, cache, messaging } = services;
    const addresses = this.details()?.addresses;
    return [
      this.toRow('database', 'SQL Server', database, {
        time: database.connection?.responseTime,
        address: addresses?.database,
      }),
      this.toRow('cache', 'Redis', cache, {
        time: cache.performance?.getOperationMs,
        address: addresses?.cache,
      }),
      this.toRow(
        'messaging',
        this.translationService.translate('systemMonitor.services.emailQueue'),
        messaging,
        { time: messaging?.responseTimeMs, address: addresses?.messaging }
      ),
    ];
  });

  problems = computed(() => this.rows().filter(({ problem }) => problem));

  checkedText = computed(() => {
    this.language();
    return this.translationService.translate('systemMonitor.checked', {
      time: this.localeService.formatTime(this.checkedAt()),
    });
  });

  sections = computed<{ titleKey: string; rows: DetailRow[] }[]>(() => {
    this.language();
    const details = this.details();
    if (!details) return [];

    const { application, resources } = details;
    const number = (value: number | null) =>
      value === null ? '—' : this.localeService.formatNumber(value);
    const megabytes = (value: number) => `${number(Math.round(value))} MB`;
    const size = this.services()?.database.statistics?.totalSizeMB;

    return [
      {
        titleKey: 'systemMonitor.application.title',
        rows: [
          {
            labelKey: 'systemMonitor.application.version',
            value: application.version ? `v${application.version}` : '—',
          },
          {
            labelKey: 'systemMonitor.application.environment',
            value: application.environment,
          },
          {
            labelKey: 'systemMonitor.application.runningFor',
            value: this.formatDuration(
              Date.parse(application.serverTime) -
                Date.parse(application.startedAt)
            ),
          },
          {
            labelKey: 'systemMonitor.application.serverTime',
            value: this.localeService.formatDateTime(application.serverTime),
          },
        ],
      },
      {
        titleKey: 'systemMonitor.resources.title',
        rows: [
          {
            labelKey: 'systemMonitor.resources.processor',
            value: `${resources.cpuPercent}%`,
          },
          {
            labelKey: 'systemMonitor.resources.memory',
            value: megabytes(resources.memoryMB),
          },
          {
            labelKey: 'systemMonitor.resources.databaseConnections',
            value:
              resources.databaseConnections === null
                ? '—'
                : this.translationService.translate(
                    'systemMonitor.resources.countOf',
                    {
                      count: resources.databaseConnections,
                      max: resources.maxDatabaseConnections,
                    }
                  ),
          },
          {
            labelKey: 'systemMonitor.resources.databaseSize',
            value: size ? megabytes(size) : '—',
          },
          {
            labelKey: 'systemMonitor.resources.cachedKeys',
            value: number(resources.cachedKeys),
          },
        ],
      },
    ];
  });

  get detailsFailed(): boolean {
    return this.details() === null;
  }

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        this.language.set(this.localeService.getCurrentLanguage());
        this.initializeTableColumns();
      });

    this.load();

    // The repetition must not keep an unattended session alive by renewing the token
    interval(REFRESH_INTERVAL)
      .pipe(
        filter(() => !this.tokenService.isExpired()),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.load());
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initializeTableColumns(): void {
    const label = (key: string) =>
      this.translationService.translate(`systemMonitor.services.${key}`);
    this.tableColumns = [
      {
        key: 'name',
        label: label('service'),
        width: '32%',
        type: 'custom',
        templateKey: 'name',
      },
      {
        key: 'status',
        label: label('status'),
        width: '18%',
        type: 'custom',
        templateKey: 'status',
      },
      {
        key: 'responseTime',
        label: label('responseTime'),
        width: '16%',
        align: 'right',
      },
    ];
    if (this.canManage) {
      this.tableColumns.push(
        { key: 'address', label: label('address'), width: '22%', type: 'code' },
        {
          key: 'actions',
          label: '',
          width: '12%',
          align: 'right',
          type: 'custom',
          templateKey: 'actions',
        }
      );
    }
  }

  load(): void {
    this.loading.set(true);
    this.healthRequest?.unsubscribe();
    this.healthRequest = this.healthCheckService
      .getSystemHealth()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: ({ services }) => {
          this.services.set(services);
          this.checkedAt.set(new Date().toISOString());
          this.error.set(null);
          this.loading.set(false);
        },
        error: error => {
          this.error.set(error.message || 'Failed to load system health');
          this.loading.set(false);
        },
      });

    if (!this.canManage) return;
    this.detailsRequest?.unsubscribe();
    this.detailsRequest = this.healthCheckService
      .getDetails()
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: details => this.details.set(details),
        error: () => this.details.set(null),
      });
  }

  /**
   * Check one service again. A lost cache connection is opened again first.
   */
  refresh({ id, problem }: ServiceRow): void {
    const checks: Record<
      ServiceId,
      () => Observable<DatabaseHealth | CacheHealth | MessagingHealth>
    > = {
      database: () => this.healthCheckService.getDatabaseHealth(),
      cache: () =>
        problem
          ? this.healthCheckService
              .recoverCache()
              .pipe(switchMap(() => this.healthCheckService.getCacheHealth()))
          : this.healthCheckService.getCacheHealth(),
      messaging: () => this.healthCheckService.getMessagingHealth(),
    };

    this.refreshing.set(id);
    checks[id]()
      .pipe(
        takeUntil(this.destroy$),
        finalize(() => this.refreshing.set(null))
      )
      .subscribe({
        next: health =>
          this.services.update(
            services => services && { ...services, [id]: health }
          ),
        error: error =>
          this.notificationService.error(
            this.translationService.translate('systemMonitor.refreshFailed'),
            error.message,
            { duration: 5000, persistent: false, autoClose: true }
          ),
      });
  }

  private toRow(
    id: ServiceId,
    technology: string,
    health: DatabaseHealth | CacheHealth | MessagingHealth | undefined,
    { time, address }: { time?: number | null; address?: string }
  ): ServiceRow {
    const healthy = health?.status === 'Healthy';
    const disabled = !health || health.status === 'Disabled';
    const status = this.translationService.translate(
      `systemMonitor.status.${healthy ? 'healthy' : disabled ? 'disabled' : 'unavailable'}`
    );
    const message = health && 'message' in health && health.message;

    return {
      id,
      name: this.translationService.translate(`systemMonitor.services.${id}`),
      technology,
      status,
      variant: healthy ? 'success' : disabled ? 'secondary' : 'danger',
      responseTime:
        healthy && time != null && time >= 0
          ? `${time < 1 ? '< 1' : this.localeService.formatNumber(time)} ms`
          : '',
      address,
      problem: healthy || disabled ? '' : health.error || message || status,
    };
  }

  /**
   * The two largest units, e.g. 3 hours 12 minutes
   */
  private formatDuration(milliseconds: number): string {
    const minutes = Math.max(0, Math.floor(milliseconds / 60000));
    const parts: [number, string][] = [
      [Math.floor(minutes / 1440), 'day'],
      [Math.floor(minutes / 60) % 24, 'hour'],
      [minutes % 60, 'minute'],
    ];
    const first = parts.findIndex(([value]) => value > 0);
    return (first < 0 ? parts.slice(-1) : parts.slice(first, first + 2))
      .map(([value, unit]) =>
        this.localeService.formatNumber(value, {
          style: 'unit',
          unit,
          unitDisplay: 'long',
        })
      )
      .join(' ');
  }
}
