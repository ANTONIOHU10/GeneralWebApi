// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/notifications/notification-center/notification-center.component.ts
import {
  Component,
  OnInit,
  OnDestroy,
  inject,
  signal,
  computed,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { Subject, timer } from 'rxjs';
import {
  distinctUntilChanged,
  filter,
  switchMap,
  takeUntil,
} from 'rxjs/operators';
import {
  BaseBadgeComponent,
  BaseButtonComponent,
  BaseDropdownComponent,
  BaseEmptyComponent,
  BaseErrorComponent,
  BaseLoadingComponent,
  BasePrivatePageContainerComponent,
  BaseSelectComponent,
  BaseTabsComponent,
  DropdownItem,
  SelectOption,
  TabItem,
} from '../../../Shared/components/base';
import { NotificationCenterService } from '@core/services/notification-center.service';
import { LocaleService } from '@core/services/locale.service';
import { TokenService } from '@core/services/token.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { Notification } from 'app/contracts/notifications/notification.model';
import { getNotificationLook, NotificationLook } from '../notification-look';

interface NotificationGroup {
  day: string;
  items: { notification: Notification; look: NotificationLook; time: string }[];
}

const TYPES = [
  'approval',
  'leave',
  'task',
  'contract',
  'employee',
  'audit',
  'system',
];

@Component({
  selector: 'app-notification-center',
  standalone: true,
  imports: [
    FormsModule,
    RouterModule,
    BaseBadgeComponent,
    BaseButtonComponent,
    BaseDropdownComponent,
    BaseEmptyComponent,
    BaseErrorComponent,
    BaseLoadingComponent,
    BasePrivatePageContainerComponent,
    BaseSelectComponent,
    BaseTabsComponent,
    TranslatePipe,
  ],
  templateUrl: './notification-center.component.html',
  styleUrls: ['./notification-center.component.scss'],
})
export class NotificationCenterComponent implements OnInit, OnDestroy {
  private notificationCenterService = inject(NotificationCenterService);
  private localeService = inject(LocaleService);
  private tokenService = inject(TokenService);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  // The service keeps the list and changes it when the user does something
  notifications = toSignal(this.notificationCenterService.notifications$, {
    initialValue: [] as Notification[],
  });
  total = toSignal(this.notificationCenterService.total$, { initialValue: 0 });
  error = toSignal(this.notificationCenterService.error$, {
    initialValue: null,
  });
  // Until then the service may still have the list of another user
  loaded = signal(false);

  tab = signal('all');
  type = signal('');
  unreadCount = computed(() => this.notifications().filter(isUnread).length);

  private tabLabels = signal<TabItem[]>([]);
  tabs = computed(() =>
    this.tabLabels().map(tab => ({
      ...tab,
      badge: this.loaded()
        ? this.notifications().filter(item => isInTab(item, tab.id)).length
        : 0,
    }))
  );

  groups = computed<NotificationGroup[]>(() => {
    this.tabLabels(); // Dates follow the language
    const groups: NotificationGroup[] = [];
    for (const notification of this.notifications()) {
      if (
        !isInTab(notification, this.tab()) ||
        (this.type() && notification.type !== this.type())
      ) {
        continue;
      }
      const day = this.localeService.formatLongDay(notification.createdAt);
      if (groups.at(-1)?.day !== day) groups.push({ day, items: [] });
      groups.at(-1)!.items.push({
        notification,
        look: getNotificationLook(notification),
        time: this.localeService.formatTime(notification.createdAt),
      });
    }
    return groups;
  });

  typeOptions: SelectOption[] = [];
  menuItems: DropdownItem[] = [];

  readonly isImportant = isImportant;

  ngOnInit(): void {
    // Wait for translations to load before initializing the texts
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.initializeTexts());

    // Load now and every 30 seconds. The repetition must not renew an expired
    // token, or the session of an idle user would never end.
    timer(0, 30000)
      .pipe(
        filter(
          tick =>
            this.tokenService.isAuthenticated() &&
            (tick === 0 || !this.tokenService.isExpired())
        ),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.loadNotifications());
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private initializeTexts(): void {
    const t = (key: string) => this.translationService.translate(key);
    this.tabLabels.set([
      { id: 'all', label: t('notifications.all') },
      { id: 'unread', label: t('notifications.unread') },
      { id: 'high', label: t('notifications.highPriority') },
    ]);
    this.typeOptions = [
      { value: '', label: t('notifications.filters.allTypes') },
      ...TYPES.map(value => ({
        value,
        label: t(`notifications.types.${value}`),
      })),
    ];
    this.menuItems = [
      { label: t('table.actions.delete'), icon: 'delete', danger: true },
    ];
  }

  loadNotifications(): void {
    this.notificationCenterService
      .loadNotifications()
      .pipe(takeUntil(this.destroy$))
      .subscribe(loaded => {
        if (loaded) this.loaded.set(true);
      });
  }

  getToggleLabelKey({ status }: Notification): string {
    return status === 'unread'
      ? 'notifications.markRead'
      : 'notifications.markUnread';
  }

  toggleReadStatus(notification: Notification): void {
    this.notificationCenterService.toggleReadStatus(notification).subscribe();
  }

  // Also marks notifications that are not in the list, so load again
  markAllAsRead(): void {
    this.notificationCenterService
      .markAllAsRead()
      .pipe(
        switchMap(() => this.notificationCenterService.loadNotifications()),
        takeUntil(this.destroy$)
      )
      .subscribe();
  }

  deleteNotification(notification: Notification): void {
    this.notificationCenterService.deleteNotification(notification).subscribe();
  }
}

function isUnread({ status }: Notification): boolean {
  return status === 'unread';
}

function isImportant({ priority }: Notification): boolean {
  return priority === 'high' || priority === 'urgent';
}

function isInTab(notification: Notification, tab: string): boolean {
  if (tab === 'unread') return isUnread(notification);
  return tab === 'all' || isImportant(notification);
}
