// Path: GeneralWebApi/Frontend/general-frontend/src/app/features/service-unavailable/service-unavailable.component.ts
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { BaseButtonComponent } from '../../Shared/components/base';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { ConnectionService } from '@core/services/connection.service';
import { NotificationService } from '../../Shared/services/notification.service';

/**
 * Fixed page shown when the backend cannot be reached
 */ import { HeaderBrandComponent } from '../../Shared/components/header/components/header-brand/header-brand.component';
import { TokenService } from '@core/services/token.service';

@Component({
  selector: 'app-service-unavailable',
  standalone: true,
  imports: [BaseButtonComponent, HeaderBrandComponent, TranslatePipe],
  templateUrl: './service-unavailable.component.html',
  styleUrl: './service-unavailable.component.scss',
})
export class ServiceUnavailableComponent implements OnInit {
  private router = inject(Router);
  private route = inject(ActivatedRoute);
  private connectionService = inject(ConnectionService);
  private notificationService = inject(NotificationService);
  private tokenService = inject(TokenService);

  private readonly homeUrl = '/private/dashboard';

  readonly stillSignedIn =
    !!this.tokenService.getRefreshToken() &&
    !this.tokenService.isRefreshTokenExpired();
  checking = signal(false);
  stillUnavailable = signal(false);

  ngOnInit(): void {
    // This page replaces the error messages of the single requests
    this.notificationService.clearByType('error');
  }

  /**
   * Return to the page the user came from
   */
  retry(): void {
    this.leaveTo(
      this.route.snapshot.queryParamMap.get('returnUrl') || this.homeUrl
    );
  }

  goToHome(): void {
    this.leaveTo(this.homeUrl);
  }

  /**
   * Leave only when the backend answers, otherwise the next page would fail as well
   */
  private async leaveTo(url: string): Promise<void> {
    this.checking.set(true);
    this.stillUnavailable.set(false);

    if (await this.connectionService.checkConnection()) {
      await this.router.navigateByUrl(url, { replaceUrl: true });
    } else {
      this.stillUnavailable.set(true);
    }
    this.checking.set(false);
  }
}
