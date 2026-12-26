// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/header/components/notification-dropdown/notification-dropdown.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnDestroy,
  inject,
  HostListener,
  ElementRef,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NotificationService } from '@core/services/notification.service';
import { TokenService } from '@core/services/token.service';
import { Notification } from 'app/contracts/notifications/notification.model';
import { catchError, of } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { Subject } from 'rxjs';
import { NotificationItemComponent } from './components/notification-item/notification-item.component';
import { BaseLoadingComponent } from '../../../base/base-loading/base-loading.component';
import { BaseEmptyComponent } from '../../../base/base-empty/base-empty.component';
import { TranslatePipe } from '@core/pipes/translate.pipe';

@Component({
  standalone: true,
  selector: 'app-notification-dropdown',
  templateUrl: './notification-dropdown.component.html',
  styleUrls: ['./notification-dropdown.component.scss'],
  imports: [
    CommonModule,
    NotificationItemComponent,
    BaseLoadingComponent,
    BaseEmptyComponent,
    TranslatePipe,
  ],
})
export class NotificationDropdownComponent implements OnDestroy {
  @Input() notificationCount = 0;
  @Output() notificationItemClick = new EventEmitter<Notification>();

  private notificationService = inject(NotificationService);
  private tokenService = inject(TokenService);
  private router = inject(Router);
  private elementRef = inject(ElementRef);
  private destroy$ = new Subject<void>();

  isOpen = false;
  recentNotifications: Notification[] = [];
  isLoadingNotifications = false;

  /**
   * Toggle dropdown open/close
   */
  toggleDropdown(event: Event): void {
    event.stopPropagation();
    this.isOpen = !this.isOpen;

    if (this.isOpen) {
      this.loadRecentNotifications();
    }
  }

  /**
   * Close dropdown when clicking outside
   */
  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (this.isOpen && !this.elementRef.nativeElement.contains(event.target)) {
      this.isOpen = false;
    }
  }

  /**
   * Load recent notifications (last 5 unread or recent)
   * Only loads if user is authenticated
   */
  private loadRecentNotifications(): void {
    // Don't load notifications if user is not authenticated
    if (!this.tokenService.isAuthenticated()) {
      this.recentNotifications = [];
      return;
    }

    if (this.isLoadingNotifications) return;

    this.isLoadingNotifications = true;
    this.notificationService
      .getNotifications(
        {
          pageNumber: 1,
          pageSize: 5,
          includeExpired: false,
        },
        true
      )
      .pipe(
        takeUntil(this.destroy$),
        catchError(error => {
          console.error('Failed to load recent notifications:', error);
          this.isLoadingNotifications = false;
          return of({ items: [], totalCount: 0, pageNumber: 1, pageSize: 5 });
        })
      )
      .subscribe({
        next: response => {
          this.recentNotifications = response.items.map(item =>
            this.notificationService.transformToNotification(item)
          );
          this.isLoadingNotifications = false;
        },
      });
  }

  /**
   * Handle view all notifications click
   */
  onViewAllClick(): void {
    this.isOpen = false;
    this.router.navigate(['/private/notifications']);
  }

  /**
   * Open the page the notification is about
   */
  onNotificationItemClick(notification: Notification): void {
    this.isOpen = false;
    this.notificationItemClick.emit(notification);
    this.router.navigateByUrl(
      notification.actionUrl ?? `/private/notifications/${notification.id}`
    );
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }
}
