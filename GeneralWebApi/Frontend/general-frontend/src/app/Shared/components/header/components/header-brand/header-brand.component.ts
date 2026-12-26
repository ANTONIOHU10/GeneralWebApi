// Path: GeneralWebApi/Frontend/general-frontend/src/app/Shared/components/header/components/header-brand/header-brand.component.ts
import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { RuntimeConfigService } from '@core/config/runtime-config.service';

@Component({
  standalone: true,
  selector: 'app-header-brand',
  templateUrl: './header-brand.component.html',
  styleUrls: ['./header-brand.component.scss'],
  imports: [CommonModule],
})
export class HeaderBrandComponent {
  readonly brandTitle = inject(RuntimeConfigService).config.appName;

  private router = inject(Router);

  /**
   * Navigate to main overview/dashboard when brand is clicked
   */
  onBrandClick(): void {
    this.router.navigate(['/private', 'dashboard']);
  }
}
