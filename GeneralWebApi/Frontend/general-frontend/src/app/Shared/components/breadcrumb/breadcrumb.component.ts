// Path: GeneralWebApi/Frontend/general-frontend/src/app/shared/components/breadcrumb/breadcrumb.component.ts
import { Component, Input, OnInit, OnDestroy, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  Router,
  NavigationEnd,
  ActivatedRoute,
  RouterModule,
} from '@angular/router';
import { filter, map, distinctUntilChanged, takeUntil } from 'rxjs/operators';
import { Subject } from 'rxjs';
import { BreadcrumbService } from '@core/services/breadcrumb.service';
import { TranslationService } from '@core/services/translation.service';

export interface BreadcrumbItem {
  label: string;
  route?: string;
  icon?: string;
  isPage?: boolean; // The page may replace the label with a name
}

@Component({
  standalone: true,
  selector: 'app-breadcrumb',
  templateUrl: './breadcrumb.component.html',
  styleUrls: ['./breadcrumb.component.scss'],
  imports: [CommonModule, RouterModule],
})
export class BreadcrumbComponent implements OnInit, OnDestroy {
  @Input() customBreadcrumbs: BreadcrumbItem[] = [];

  breadcrumbs: BreadcrumbItem[] = [];

  // Inject services using inject() function
  private router = inject(Router);
  private activatedRoute = inject(ActivatedRoute);
  private translationService = inject(TranslationService);
  private destroy$ = new Subject<void>();

  readonly pageName = inject(BreadcrumbService).pageName;

  // Route to breadcrumb mapping (using translation keys)
  private getRouteMap(): Record<string, { labelKey: string; icon: string }[]> {
    return {
      '/private/dashboard': [
        { labelKey: 'breadcrumb.dashboard', icon: 'dashboard' },
      ],
      '/private/tasks': [{ labelKey: 'breadcrumb.tasks', icon: 'task_alt' }],
      '/private/assistant': [
        { labelKey: 'breadcrumb.assistant', icon: 'forum' },
      ],
      '/private/approvals': [
        { labelKey: 'breadcrumb.myApprovals', icon: 'approval' },
      ],
      '/private/leave': [
        { labelKey: 'breadcrumb.leave', icon: 'event_available' },
      ],
      '/private/leave-approvals': [
        { labelKey: 'breadcrumb.leaveApprovals', icon: 'rule' },
      ],
      '/private/my-details': [
        { labelKey: 'breadcrumb.myDetails', icon: 'contact_mail' },
      ],
      '/private/security': [{ labelKey: 'security.title', icon: 'security' }],
      '/private/contact-changes': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.contactChanges', icon: 'edit_location_alt' },
      ],
      '/private/leave-search': [
        { labelKey: 'breadcrumb.leaveSearch', icon: 'date_range' },
      ],
      '/private/notifications': [
        { labelKey: 'breadcrumb.notifications', icon: 'notifications' },
      ],
      '/private/employees': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.employeeList', icon: 'people' },
      ],
      '/private/departments': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.departments', icon: 'business' },
      ],
      '/private/positions': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.positions', icon: 'work' },
      ],
      '/private/statistics': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.statistics', icon: 'insights' },
      ],
      '/private/benefits': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.benefits', icon: 'redeem' },
      ],
      '/private/budgets': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.budgets', icon: 'account_balance_wallet' },
      ],
      '/private/projects': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.projects', icon: 'folder_open' },
      ],
      '/private/onboarding': [
        { labelKey: 'breadcrumb.hrManagement', icon: 'people' },
        { labelKey: 'breadcrumb.onboarding', icon: 'person_add' },
      ],
      '/private/contracts': [
        { labelKey: 'breadcrumb.contractManagement', icon: 'description' },
        { labelKey: 'breadcrumb.contracts', icon: 'description' },
      ],
      '/private/contract-approvals': [
        { labelKey: 'breadcrumb.contractManagement', icon: 'description' },
        { labelKey: 'breadcrumb.contractApprovals', icon: 'check_circle' },
      ],
      '/private/contract-templates': [
        { labelKey: 'breadcrumb.contractManagement', icon: 'description' },
        { labelKey: 'breadcrumb.contractTemplates', icon: 'content_copy' },
      ],
      '/private/contract-reminders': [
        { labelKey: 'breadcrumb.contractManagement', icon: 'description' },
        { labelKey: 'breadcrumb.expiryReminders', icon: 'schedule' },
      ],
      '/private/identity-documents': [
        { labelKey: 'breadcrumb.documentCenter', icon: 'folder' },
        { labelKey: 'breadcrumb.identityDocuments', icon: 'badge' },
      ],
      '/private/education': [
        { labelKey: 'breadcrumb.documentCenter', icon: 'folder' },
        { labelKey: 'breadcrumb.education', icon: 'school' },
      ],
      '/private/certifications': [
        { labelKey: 'breadcrumb.documentCenter', icon: 'folder' },
        { labelKey: 'breadcrumb.certifications', icon: 'emoji_events' },
      ],
      '/private/users': [
        { labelKey: 'breadcrumb.systemManagement', icon: 'settings' },
        { labelKey: 'breadcrumb.users', icon: 'person' },
      ],
      '/private/roles': [
        { labelKey: 'breadcrumb.systemManagement', icon: 'settings' },
        { labelKey: 'breadcrumb.roles', icon: 'key' },
      ],
      '/private/permissions': [
        { labelKey: 'breadcrumb.systemManagement', icon: 'settings' },
        { labelKey: 'breadcrumb.permissions', icon: 'security' },
      ],
      '/private/data-retention': [
        { labelKey: 'breadcrumb.systemManagement', icon: 'settings' },
        { labelKey: 'breadcrumb.dataRetention', icon: 'auto_delete' },
      ],
      '/private/settings': [
        { labelKey: 'breadcrumb.systemManagement', icon: 'settings' },
        { labelKey: 'breadcrumb.companySettings', icon: 'tune' },
      ],
      '/private/audit-logs': [
        { labelKey: 'breadcrumb.monitoringAudit', icon: 'monitor' },
        { labelKey: 'breadcrumb.auditLogs', icon: 'history' },
      ],
      '/private/system-monitor': [
        { labelKey: 'breadcrumb.monitoringAudit', icon: 'monitor' },
        { labelKey: 'breadcrumb.systemMonitor', icon: 'monitor' },
      ],
    };
  }

  ngOnInit(): void {
    // Wait for translations to load before initializing breadcrumbs
    this.translationService
      .getTranslationsLoaded$()
      .pipe(
        distinctUntilChanged(),
        filter(loaded => loaded),
        takeUntil(this.destroy$)
      )
      .subscribe(() => {
        // Listen to route changes
        this.router.events
          .pipe(
            filter(event => event instanceof NavigationEnd),
            map(() => this.activatedRoute),
            takeUntil(this.destroy$)
          )
          .subscribe(() => {
            this.updateBreadcrumbs();
          });

        // Initial breadcrumb update
        this.updateBreadcrumbs();
      });
  }

  private updateBreadcrumbs(): void {
    if (this.customBreadcrumbs.length > 0) {
      // Translate custom breadcrumbs if they contain translation keys
      this.breadcrumbs = this.customBreadcrumbs.map(item => ({
        ...item,
        label: this.translationService.translate(item.label) || item.label,
      }));
      return;
    }

    const url = this.router.url.split('?')[0];
    const routeMap = this.getRouteMap();

    // Detail pages show their list and the number of the item
    const [, listUrl, id, hierarchy] =
      url.match(
        /^(\/private\/(?:employees|projects|contracts|approvals|contract-approvals|notifications))\/(\d+)(\/hierarchy)?$/
      ) ?? [];

    const routeConfig = routeMap[listUrl ?? url] || [
      { labelKey: 'breadcrumb.dashboard', icon: 'dashboard' },
    ];

    // Translate breadcrumb labels
    this.breadcrumbs = routeConfig.map(config => ({
      label: this.translationService.translate(config.labelKey),
      icon: config.icon,
      route: this.getRouteForBreadcrumb(config.labelKey),
    }));

    if (id) {
      this.breadcrumbs.push({
        label: listUrl.endsWith('approvals')
          ? this.translationService.translate(
              'contractApprovals.requestNumber',
              { id }
            )
          : `#${id}`,
        icon: this.breadcrumbs[0].icon,
        route: hierarchy && `${listUrl}/${id}`,
        isPage: true,
      });
    }
    if (hierarchy) {
      this.breadcrumbs.push({
        label: this.translationService.translate('employees.hierarchy.title'),
        icon: this.breadcrumbs[0].icon,
      });
    }
  }

  /**
   * Get route path for breadcrumb item based on translation key
   */
  private getRouteForBreadcrumb(labelKey: string): string | undefined {
    const routeMap: Record<string, string> = {
      'breadcrumb.dashboard': '/private/dashboard',
      'breadcrumb.tasks': '/private/tasks',
      'breadcrumb.myApprovals': '/private/approvals',
      'breadcrumb.leave': '/private/leave',
      'breadcrumb.leaveApprovals': '/private/leave-approvals',
      'breadcrumb.assistant': '/private/assistant',
      'breadcrumb.leaveSearch': '/private/leave-search',
      'breadcrumb.myDetails': '/private/my-details',
      'security.title': '/private/security',
      'breadcrumb.contactChanges': '/private/contact-changes',
      'breadcrumb.notifications': '/private/notifications',
      'breadcrumb.hrManagement': '/private/employees',
      'breadcrumb.employeeList': '/private/employees',
      'breadcrumb.departments': '/private/departments',
      'breadcrumb.positions': '/private/positions',
      'breadcrumb.statistics': '/private/statistics',
      'breadcrumb.benefits': '/private/benefits',
      'breadcrumb.budgets': '/private/budgets',
      'breadcrumb.projects': '/private/projects',
      'breadcrumb.onboarding': '/private/onboarding',
      'breadcrumb.contractManagement': '/private/contracts',
      'breadcrumb.contracts': '/private/contracts',
      'breadcrumb.contractApprovals': '/private/contract-approvals',
      'breadcrumb.contractTemplates': '/private/contract-templates',
      'breadcrumb.expiryReminders': '/private/contract-reminders',
      'breadcrumb.documentCenter': '/private/identity-documents',
      'breadcrumb.identityDocuments': '/private/identity-documents',
      'breadcrumb.education': '/private/education',
      'breadcrumb.certifications': '/private/certifications',
      'breadcrumb.systemManagement': '/private/users',
      'breadcrumb.users': '/private/users',
      'breadcrumb.roles': '/private/roles',
      'breadcrumb.permissions': '/private/permissions',
      'breadcrumb.dataRetention': '/private/data-retention',
      'breadcrumb.companySettings': '/private/settings',
      'breadcrumb.monitoringAudit': '/private/audit-logs',
      'breadcrumb.auditLogs': '/private/audit-logs',
      'breadcrumb.systemMonitor': '/private/system-monitor',
    };
    return routeMap[labelKey];
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  /**
   * Navigate to breadcrumb route
   */
  navigateTo(item: BreadcrumbItem): void {
    if (item.route) {
      this.router.navigate([item.route]);
    }
  }

  /**
   * Check if breadcrumb item is clickable
   */
  isClickable(item: BreadcrumbItem): boolean {
    return !!item.route;
  }
}
