import { Routes } from '@angular/router';
import { provideEffects } from '@ngrx/effects';
import { provideState } from '@ngrx/store';
import { PrivateLayoutComponent } from '@layout/privatePage';
import { DepartmentEffects } from './store/department/department.effects';
import { departmentReducer } from './store/department/department.reducer';
import { EmployeeEffects } from './store/employee/employee.effects';
import { employeeReducer } from './store/employee/employee.reducer';
import { PositionEffects } from './store/position/position.effects';
import { positionReducer } from './store/position/position.reducer';

/**
 * Everything behind the login, downloaded apart from the login page. Each page
 * is a file of its own: a new one needs loadComponent, or it makes the start slower
 */
export const PRIVATE_ROUTES: Routes = [
  {
    path: '',
    component: PrivateLayoutComponent,
    providers: [
      provideState('employee', employeeReducer),
      provideState('department', departmentReducer),
      provideState('position', positionReducer),
      provideEffects([EmployeeEffects, DepartmentEffects, PositionEffects]),
    ],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },

      // 🏠 Workspace
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then(
            m => m.DashboardComponent
          ),
      },
      {
        path: 'tasks',
        loadComponent: () =>
          import('./features/tasks/task-list.component').then(
            m => m.TaskListComponent
          ),
      },
      {
        path: 'assistant',
        loadComponent: () =>
          import('./features/assistant/assistant.component').then(
            m => m.AssistantComponent
          ),
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import(
            './features/notifications/notification-center/notification-center.component'
          ).then(m => m.NotificationCenterComponent),
      },
      {
        path: 'notifications/:id',
        loadComponent: () =>
          import(
            './features/notifications/notification-detail/notification-detail.component'
          ).then(m => m.NotificationDetailComponent),
      },
      {
        path: 'approvals',
        loadComponent: () =>
          import(
            './features/approvals/approval-list/approval-list.component'
          ).then(m => m.ApprovalListComponent),
      },
      {
        path: 'approvals/:id',
        loadComponent: () =>
          import(
            './features/contract-approvals/contract-approval-detail/contract-approval-detail.component'
          ).then(m => m.ContractApprovalDetailComponent),
      },
      {
        path: 'leave',
        loadComponent: () =>
          import('./features/leave/leave-list/leave-list.component').then(
            m => m.LeaveListComponent
          ),
      },
      {
        path: 'leave-approvals',
        loadComponent: () =>
          import(
            './features/leave/leave-approval-list/leave-approval-list.component'
          ).then(m => m.LeaveApprovalListComponent),
      },
      {
        path: 'leave-search',
        loadComponent: () =>
          import('./features/leave/leave-search/leave-search.component').then(
            m => m.LeaveSearchComponent
          ),
      },
      {
        path: 'my-details',
        loadComponent: () =>
          import(
            './features/self-service/my-details/my-details.component'
          ).then(m => m.MyDetailsComponent),
      },
      {
        path: 'security',
        loadComponent: () =>
          import('./features/security/security.component').then(
            m => m.SecurityComponent
          ),
      },

      // 👥 HR Management
      {
        path: 'employees',
        loadComponent: () =>
          import(
            './features/employees/employee-list/employee-list.component'
          ).then(m => m.EmployeeListComponent),
      },
      {
        path: 'employees/:id',
        loadComponent: () =>
          import(
            './features/employees/employee-detail/employee-detail.component'
          ).then(m => m.EmployeeDetailComponent),
      },
      {
        path: 'employees/:id/hierarchy',
        loadComponent: () =>
          import(
            './features/employees/employee-hierarchy/employee-hierarchy.component'
          ).then(m => m.EmployeeHierarchyComponent),
      },
      {
        path: 'departments',
        loadComponent: () =>
          import(
            './features/departments/department-list/department-list.component'
          ).then(m => m.DepartmentListComponent),
      },
      {
        path: 'positions',
        loadComponent: () =>
          import(
            './features/positions/position-list/position-list.component'
          ).then(m => m.PositionListComponent),
      },
      {
        path: 'statistics',
        loadComponent: () =>
          import('./features/statistics/statistics.component').then(
            m => m.StatisticsComponent
          ),
      },
      {
        path: 'budgets',
        loadComponent: () =>
          import('./features/budgets/budgets.component').then(
            m => m.BudgetsComponent
          ),
      },
      {
        path: 'benefits',
        loadComponent: () =>
          import('./features/benefit-batch/benefit-batch.component').then(
            m => m.BenefitBatchComponent
          ),
      },
      {
        path: 'projects',
        loadComponent: () =>
          import(
            './features/projects/project-list/project-list.component'
          ).then(m => m.ProjectListComponent),
      },
      {
        path: 'projects/:id',
        loadComponent: () =>
          import(
            './features/projects/project-detail/project-detail.component'
          ).then(m => m.ProjectDetailComponent),
      },
      {
        path: 'onboarding',
        loadComponent: () =>
          import(
            './features/onboarding/onboarding-list/onboarding-list.component'
          ).then(m => m.OnboardingListComponent),
      },
      {
        path: 'contact-changes',
        loadComponent: () =>
          import(
            './features/self-service/contact-change-list/contact-change-list.component'
          ).then(m => m.ContactChangeListComponent),
      },

      // 📄 Contract Management
      {
        path: 'contracts',
        loadComponent: () =>
          import(
            './features/contracts/contract-list/contract-list.component'
          ).then(m => m.ContractListComponent),
      },
      {
        path: 'contracts/:id',
        loadComponent: () =>
          import(
            './features/contracts/contract-detail/contract-detail.component'
          ).then(m => m.ContractDetailComponent),
      },
      {
        path: 'contract-approvals',
        loadComponent: () =>
          import(
            './features/contract-approvals/contract-approval-list/contract-approval-list.component'
          ).then(m => m.ContractApprovalListComponent),
      },
      {
        path: 'contract-approvals/:id',
        loadComponent: () =>
          import(
            './features/contract-approvals/contract-approval-detail/contract-approval-detail.component'
          ).then(m => m.ContractApprovalDetailComponent),
      },
      {
        path: 'contract-templates',
        loadComponent: () =>
          import(
            './features/contract-templates/contract-template-list/contract-template-list.component'
          ).then(m => m.ContractTemplateListComponent),
      },
      {
        path: 'contract-reminders',
        loadComponent: () =>
          import(
            './features/contract-reminders/contract-reminder-list/contract-reminder-list.component'
          ).then(m => m.ContractReminderListComponent),
      },

      // 📁 Document Center
      {
        path: 'identity-documents',
        loadComponent: () =>
          import(
            './features/identity-documents/identity-document-list/identity-document-list.component'
          ).then(m => m.IdentityDocumentListComponent),
      },
      {
        path: 'education',
        loadComponent: () =>
          import(
            './features/education/education-list/education-list.component'
          ).then(m => m.EducationListComponent),
      },
      {
        path: 'certifications',
        loadComponent: () =>
          import(
            './features/certifications/certification-list/certification-list.component'
          ).then(m => m.CertificationListComponent),
      },

      // ⚙️ System Management
      {
        path: 'users',
        loadComponent: () =>
          import('./features/users/user-list/user-list.component').then(
            m => m.UserListComponent
          ),
      },
      {
        path: 'roles',
        loadComponent: () =>
          import('./features/roles/role-list/role-list.component').then(
            m => m.RoleListComponent
          ),
      },
      {
        path: 'permissions',
        loadComponent: () =>
          import(
            './features/permissions/permission-list/permission-list.component'
          ).then(m => m.PermissionListComponent),
      },
      {
        path: 'data-retention',
        loadComponent: () =>
          import(
            './features/data-retention/data-retention-list.component'
          ).then(m => m.DataRetentionListComponent),
      },
      {
        path: 'settings',
        loadComponent: () =>
          import('./features/company-settings/company-settings.component').then(
            m => m.CompanySettingsComponent
          ),
      },

      // 📊 Monitoring & Audit
      {
        path: 'audit-logs',
        loadComponent: () =>
          import(
            './features/audit-logs/audit-log-list/audit-log-list.component'
          ).then(m => m.AuditLogListComponent),
      },
      {
        path: 'system-monitor',
        loadComponent: () =>
          import(
            './features/system-monitor/system-monitor/system-monitor.component'
          ).then(m => m.SystemMonitorComponent),
      },
    ],
  },
];
