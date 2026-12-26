// Path: GeneralWebApi/Frontend/general-frontend/src/app/layout/public-layout.component.ts
import { Component, inject } from '@angular/core';
import { RouterOutlet, Router, NavigationEnd } from '@angular/router';
import { CommonModule } from '@angular/common';
import { filter } from 'rxjs/operators';

@Component({
  standalone: true,
  selector: 'app-public-layout',
  templateUrl: './public-layout.component.html',
  styleUrls: ['./public-layout.component.scss'],
  imports: [CommonModule, RouterOutlet],
})
export class PublicLayoutComponent {
  private router = inject(Router);
  showHeader = true;
  showFooter = true;

  constructor() {
    // Check current route and listen for route changes
    this.checkRoute();
    this.router.events
      .pipe(filter(event => event instanceof NavigationEnd))
      .subscribe(() => {
        this.checkRoute();
      });
  }

  /**
   * Check current route and hide header/footer on login, forgot password, reset password, and contact admin pages
   */
  private checkRoute(): void {
    const url = this.router.url;
    const isAuthPage =
      url === '/login' ||
      url === '/' ||
      url === '' ||
      url.startsWith('/forgot-password') ||
      url.startsWith('/reset-password') ||
      url.startsWith('/contact-admin');

    this.showHeader = !isAuthPage;
    this.showFooter = !isAuthPage;
  }
}
