// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/sidebar/sidebar.component.ts
import {
  Component,
  Input,
  Output,
  EventEmitter,
  OnInit,
  OnDestroy,
  inject,
} from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  NavigationEnd,
  Router,
  RouterLink,
  RouterLinkActive,
} from '@angular/router';
import { FormsModule } from '@angular/forms';
import { AuthService } from '@core/services/auth.service';
import { TranslationService } from '@core/services/translation.service';
import { TranslatePipe } from '@core/pipes/translate.pipe';
import { Subject } from 'rxjs';
import { filter, takeUntil } from 'rxjs/operators';
import { HeaderBrandComponent } from '../header/components/header-brand/header-brand.component';

export interface NavItem {
  label: string;
  icon: string;
  route: string;
  /** Only shown to these roles. Default: everybody. */
  roles?: string[];
}

export interface NavSection {
  title: string; // Translation key, not translated text
  items: NavItem[];
  expandable?: boolean;
  expanded?: boolean;
}

@Component({
  standalone: true,
  selector: 'app-sidebar',
  templateUrl: './sidebar.component.html',
  styleUrls: ['./sidebar.component.scss'],
  imports: [
    CommonModule,
    RouterLink,
    RouterLinkActive,
    FormsModule,
    TranslatePipe,
    HeaderBrandComponent,
  ],
})
export class SidebarComponent implements OnInit, OnDestroy {
  @Input() isOpen = false;
  @Input() notificationCount = 0;
  searchQuery = '';
  filteredSections: NavSection[] = [];

  private translationService = inject(TranslationService);
  private router = inject(Router);
  private userRoles = inject(AuthService).getRolesFromToken();
  private destroy$ = new Subject<void>();

  @Input() navSections: NavSection[] = [
    {
      title: 'sidebar.workspace',
      items: [
        {
          label: 'sidebar.dashboard',
          icon: 'dashboard',
          route: '/private/dashboard',
        },
        { label: 'sidebar.tasks', icon: 'task_alt', route: '/private/tasks' },
        {
          label: 'sidebar.assistant',
          icon: 'forum',
          route: '/private/assistant',
        },
        {
          label: 'sidebar.myApprovals',
          icon: 'approval',
          route: '/private/approvals',
        },
        {
          label: 'sidebar.leave',
          icon: 'event_available',
          route: '/private/leave',
        },
        {
          label: 'sidebar.leaveApprovals',
          icon: 'rule',
          route: '/private/leave-approvals',
        },
        {
          label: 'sidebar.leaveSearch',
          icon: 'date_range',
          route: '/private/leave-search',
        },
        {
          label: 'sidebar.myDetails',
          icon: 'contact_mail',
          route: '/private/my-details',
        },
        {
          label: 'sidebar.notifications',
          icon: 'notifications',
          route: '/private/notifications',
        },
      ],
      expandable: true,
      expanded: true,
    },
    {
      title: 'sidebar.hrManagement',
      items: [
        {
          label: 'sidebar.employees',
          icon: 'people',
          route: '/private/employees',
        },
        {
          label: 'sidebar.departments',
          icon: 'business',
          route: '/private/departments',
        },
        {
          label: 'sidebar.positions',
          icon: 'work',
          route: '/private/positions',
        },
        {
          label: 'sidebar.statistics',
          icon: 'insights',
          route: '/private/statistics',
        },
        {
          label: 'sidebar.benefits',
          icon: 'redeem',
          route: '/private/benefits',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
        {
          label: 'sidebar.budgets',
          icon: 'account_balance_wallet',
          route: '/private/budgets',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
        {
          label: 'sidebar.projects',
          icon: 'folder_open',
          route: '/private/projects',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
        {
          label: 'sidebar.onboarding',
          icon: 'checklist',
          route: '/private/onboarding',
        },
        {
          label: 'sidebar.contactChanges',
          icon: 'edit_location_alt',
          route: '/private/contact-changes',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
      ],
      expandable: true,
      expanded: true,
    },
    {
      title: 'sidebar.contractManagement',
      items: [
        {
          label: 'sidebar.contracts',
          icon: 'description',
          route: '/private/contracts',
        },
        {
          label: 'sidebar.contractApprovals',
          icon: 'check_circle',
          route: '/private/contract-approvals',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
        {
          label: 'sidebar.contractTemplates',
          icon: 'content_copy',
          route: '/private/contract-templates',
        },
        {
          label: 'sidebar.contractReminders',
          icon: 'schedule',
          route: '/private/contract-reminders',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
      ],
      expandable: true,
      expanded: true,
    },
    {
      title: 'sidebar.documentCenter',
      items: [
        {
          label: 'sidebar.education',
          icon: 'school',
          route: '/private/education',
        },
        {
          label: 'sidebar.certifications',
          icon: 'workspace_premium',
          route: '/private/certifications',
        },
        {
          label: 'sidebar.identityDocuments',
          icon: 'badge',
          route: '/private/identity-documents',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
      ],
      expandable: true,
      expanded: true,
    },
    {
      title: 'sidebar.systemManagement',
      items: [
        { label: 'sidebar.users', icon: 'person', route: '/private/users' },
        // Roles and permissions are left out: the API does not check them yet
        {
          label: 'sidebar.dataRetention',
          icon: 'auto_delete',
          route: '/private/data-retention',
          roles: ['Admin'], // Same rule as the API
        },
        {
          label: 'sidebar.companySettings',
          icon: 'tune',
          route: '/private/settings',
          roles: ['Admin'], // Same rule as the API
        },
      ],
      expandable: true,
      expanded: true,
    },
    {
      title: 'sidebar.monitoringAudit',
      items: [
        {
          label: 'sidebar.auditLogs',
          icon: 'history',
          route: '/private/audit-logs',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
        {
          label: 'sidebar.systemMonitor',
          icon: 'monitor',
          route: '/private/system-monitor',
          roles: ['Admin', 'Manager'], // Same rule as the API
        },
      ],
      expandable: true,
      expanded: true,
    },
  ];

  @Output() closeSidebar = new EventEmitter<void>();

  constructor() {
    this.filteredSections = [];
  }

  ngOnInit(): void {
    for (const section of this.navSections) {
      section.items = section.items.filter(
        ({ roles }) => !roles || roles.some(r => this.userRoles.includes(r))
      );
    }
    this.applyTranslations();

    // Keep the section of the current page open
    this.expandCurrentSection();
    this.router.events
      .pipe(
        filter(event => event instanceof NavigationEnd),
        takeUntil(this.destroy$)
      )
      .subscribe(() => this.expandCurrentSection());

    // Listen to language changes
    this.translationService
      .getTranslationsLoaded$()
      .pipe(takeUntil(this.destroy$))
      .subscribe(() => {
        this.applyTranslations();
      });
  }

  /**
   * Apply translations to navigation sections
   * Note: We keep the original translation keys and let the template handle translation
   * This prevents issues when translations reload
   */
  private applyTranslations(): void {
    if (!this.translationService.isLoaded()) {
      // Wait a bit for translations to load
      setTimeout(() => this.applyTranslations(), 100);
      return;
    }

    // Keep original translation keys, don't replace them
    // The template will handle translation via translate pipe
    this.filteredSections = [...this.navSections];

    // Update search if there's a query
    if (this.searchQuery.trim()) {
      this.onSearchChange();
    }
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Get search placeholder text
   */
  getSearchPlaceholder(): string {
    return this.translationService.translate('common.search') + '...';
  }

  /**
   * Handle sidebar close
   */
  onCloseSidebar(): void {
    this.closeSidebar.emit();
  }

  /**
   * Expand the section that contains the current page
   */
  private expandCurrentSection(): void {
    const path = this.router.url.split('?')[0];
    const section = this.navSections.find(({ items }) =>
      items.some(
        item => path === item.route || path.startsWith(item.route + '/')
      )
    );
    if (section) {
      section.expanded = true;
    }
  }

  /**
   * Toggle section expansion
   */
  toggleSection(section: NavSection): void {
    if (section.expandable) {
      section.expanded = !section.expanded;
    }
  }

  /**
   * Handle search input change
   */
  onSearchChange(): void {
    if (!this.searchQuery.trim()) {
      this.applyTranslations();
      return;
    }

    const query = this.searchQuery.toLowerCase();
    // Translate for search comparison only, but keep original keys in the result
    this.filteredSections = this.navSections
      .map(section => {
        const translatedTitle = this.translationService.translate(
          section.title
        );
        const filteredItems = section.items.filter(item => {
          const translatedLabel = this.translationService.translate(item.label);
          return (
            translatedLabel.toLowerCase().includes(query) ||
            translatedTitle.toLowerCase().includes(query)
          );
        });

        if (filteredItems.length > 0) {
          // Keep original translation keys, not translated text
          return { ...section, items: filteredItems, expanded: true };
        }
        return null;
      })
      .filter(section => section !== null) as NavSection[];
  }
}
