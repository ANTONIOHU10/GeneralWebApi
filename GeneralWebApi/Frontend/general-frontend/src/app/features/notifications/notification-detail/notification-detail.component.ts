// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/notifications/notification-detail/notification-detail.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  computed,
  inject,
  signal,
} from '@angular/core';
import { JsonPipe } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Subject, Subscription } from 'rxjs';
import { distinctUntilChanged, filter, takeUntil } from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDropdownComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  DropdownItem,
} from '../../../Shared/components/base';
import { NotificationService } from '@core/services/notification.service';
import { NotificationCenterService } from '@core/services/notification-center.service';
import { LocaleService } from '@core/services/locale.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { asUtc } from '@core/utils/date.util';
import { Notification } from 'app/contracts/notifications/notification.model';
import { getApprovalResult } from '../notification-look';

interface DetailRow {
  labelKey: string;
  value: string;
  link?: string[];
}

@Component({
  selector: 'app-notification-detail',
  standalone: true,
  imports: [
    JsonPipe,
    RouterModule,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDropdownComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    TranslatePipe,
  ],
  templateUrl: './notification-detail.component.html',
  styleUrls: ['./notification-detail.component.scss'],
})
export class NotificationDetailComponent implements OnInit, OnDestroy {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private notificationService = inject(NotificationService);
  private notificationCenterService = inject(NotificationCenterService);
  private localeService = inject(LocaleService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();
  private loadRequest?: Subscription;

  notification = signal<Notification | null>(null);
  error = signal<string | null>(null);
  private language = signal(''); // Texts and dates follow the language
  menuItems: DropdownItem[] = [];

  result = computed(() => {
    const notification = this.notification();
    return notification && getApprovalResult(notification);
  });

  reason = computed(() => this.getMetadata('rejectionReason'));

  actionLabelKey = computed(() => {
    const { actionUrl = '', actionLabel } = this.notification() ?? {};
    if (actionUrl.startsWith('/private/contracts')) {
      return 'notifications.viewContract';
    }
    if (actionUrl.startsWith('/private/leave')) {
      return 'notifications.viewLeave';
    }
    if (actionUrl.startsWith('/private/onboarding')) {
      return 'notifications.viewChecklist';
    }
    if (/^\/private\/(my-details|contact-changes)/.test(actionUrl)) {
      return 'notifications.viewRequest';
    }
    if (actionUrl.startsWith('/private/security')) {
      return 'security.title';
    }
    return actionUrl.startsWith('/private/approvals')
      ? 'notifications.viewApproval'
      : actionLabel || 'notifications.viewDetails';
  });

  details = computed<DetailRow[]>(() => {
    this.language();
    const notification = this.notification();
    if (!notification) return [];

    const contractId = this.getMetadata('contractId');
    const approvalId =
      notification.type === 'approval' ? notification.sourceId : undefined;
    const time = (value?: string | null) =>
      value ? this.localeService.formatDateTime(asUtc(value)) : '';

    return [
      {
        labelKey: 'notifications.detail.employee',
        value: this.getMetadata('employeeName'),
      },
      {
        labelKey: 'notifications.detail.contract',
        value: contractId && `#${contractId}`,
        link: ['/private/contracts', contractId ?? ''],
      },
      {
        labelKey: 'notifications.detail.approvalRequest',
        value: approvalId ? `#${approvalId}` : '',
        link: ['/private/approvals', approvalId ?? ''],
      },
      {
        labelKey: 'notifications.detail.step',
        value: this.getMetadata('stepName'),
      },
      {
        labelKey: 'notifications.detail.rejectedAt',
        value: time(this.getMetadata('rejectedAt')),
      },
      {
        labelKey: 'notifications.detail.approvedAt',
        value: time(this.getMetadata('approvedAt')),
      },
      {
        labelKey: 'notifications.detail.type',
        value: this.translationService.translate(
          `notifications.types.${notification.type}`
        ),
      },
      { labelKey: 'notifications.readAt', value: time(notification.readAt) },
    ].filter(({ value }) => value);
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
      .subscribe(() => {
        this.language.set(this.localeService.getCurrentLanguage());
        this.menuItems = [
          {
            label: this.translationService.translate('table.actions.delete'),
            icon: 'delete',
            danger: true,
          },
        ];
      });

    this.route.params
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => this.load());
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  load(): void {
    this.notification.set(null);
    this.error.set(null);
    this.loadRequest?.unsubscribe();
    this.loadRequest = this.notificationService
      .getNotificationById(Number(this.route.snapshot.params['id']))
      .pipe(takeUntil(this.destroy$))
      .subscribe({
        next: dto =>
          this.notification.set(
            this.notificationService.transformToNotification(dto)
          ),
        error: error =>
          this.error.set(error.message || 'Failed to load notification'),
      });
  }

  private getMetadata(key: string): string {
    return String(this.notification()?.metadata?.[key] ?? '');
  }

  formatDateTime(time: string): string {
    return this.localeService.formatDateTime(time);
  }

  openAction({ actionUrl }: Notification): void {
    this.router.navigateByUrl(actionUrl!);
  }

  toggleReadStatus(notification: Notification): void {
    this.notificationCenterService
      .toggleReadStatus(notification)
      .pipe(takeUntil(this.destroy$))
      .subscribe(() =>
        this.notification.set(
          notification.status === 'unread'
            ? {
                ...notification,
                status: 'read',
                readAt: new Date().toISOString(),
              }
            : { ...notification, status: 'unread', readAt: undefined }
        )
      );
  }

  deleteNotification(notification: Notification): void {
    this.notificationCenterService
      .deleteNotification(notification)
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => this.router.navigate(['/private/notifications']));
  }
}
