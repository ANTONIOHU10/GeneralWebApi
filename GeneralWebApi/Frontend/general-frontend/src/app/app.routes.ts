import { Routes } from '@angular/router';
import { authGuard } from '@core/guards/auth.guard';
import { LoginComponent } from '@features/auth/login/login.component';
import { PrivateLayoutComponent } from '@layout/privatePage';
import { PublicLayoutComponent } from '@layout/publicPage';
import { ServiceUnavailableComponent } from '@features/service-unavailable/service-unavailable.component';

// Import placeholder components (to be created)
import { DashboardComponent } from './features/dashboard/dashboard.component';
import { TaskListComponent } from './features/tasks/task-list.component';
import { NotificationCenterComponent } from './features/notifications/notification-center/notification-center.component';
import { NotificationDetailComponent } from './features/notifications/notification-detail/notification-detail.component';
import { ApprovalListComponent } from './features/approvals/approval-list/approval-list.component';
import { LeaveListComponent } from './features/leave/leave-list/leave-list.component';
import { LeaveSearchComponent } from './features/leave/leave-search/leave-search.component';
import { LeaveApprovalListComponent } from './features/leave/leave-approval-list/leave-approval-list.component';
import { ContractApprovalDetailComponent } from './features/contract-approvals/contract-approval-detail/contract-approval-detail.component';
import { EmployeeListComponent } from './features/employees/employee-list/employee-list.component';
import { EmployeeDetailComponent } from './features/employees/employee-detail/employee-detail.component';
import { EmployeeHierarchyComponent } from './features/employees/employee-hierarchy/employee-hierarchy.component';
import { DepartmentListComponent } from './features/departments/department-list/department-list.component';
import { PositionListComponent } from './features/positions/position-list/position-list.component';
import { OnboardingListComponent } from './features/onboarding/onboarding-list/onboarding-list.component';
import { ContactChangeListComponent } from './features/self-service/contact-change-list/contact-change-list.component';
import { SecurityComponent } from './features/security/security.component';
import { MyDetailsComponent } from './features/self-service/my-details/my-details.component';
import { ContractDetailComponent } from './features/contracts/contract-detail/contract-detail.component';
import { ContractListComponent } from './features/contracts/contract-list/contract-list.component';
import { ContractApprovalListComponent } from './features/contract-approvals/contract-approval-list/contract-approval-list.component';
import { ContractTemplateListComponent } from './features/contract-templates/contract-template-list/contract-template-list.component';
import { ContractReminderListComponent } from './features/contract-reminders/contract-reminder-list/contract-reminder-list.component';
import { IdentityDocumentListComponent } from './features/identity-documents/identity-document-list/identity-document-list.component';
import { EducationListComponent } from './features/education/education-list/education-list.component';
import { CertificationListComponent } from './features/certifications/certification-list/certification-list.component';
import { UserListComponent } from './features/users/user-list/user-list.component';
import { RoleListComponent } from './features/roles/role-list/role-list.component';
import { PermissionListComponent } from './features/permissions/permission-list/permission-list.component';
import { DataRetentionListComponent } from './features/data-retention/data-retention-list.component';
import { CompanySettingsComponent } from './features/company-settings/company-settings.component';
import { AuditLogListComponent } from './features/audit-logs/audit-log-list/audit-log-list.component';
import { SystemMonitorComponent } from './features/system-monitor/system-monitor/system-monitor.component';

export const routes: Routes = [
  {
    //auth/login
    path: '',
    component: PublicLayoutComponent,
    children: [
      { path: '', redirectTo: 'login', pathMatch: 'full' },
      { path: 'login', component: LoginComponent },
      {
        path: 'forgot-password',
        loadComponent: () =>
          import(
            './features/auth/forgot-password/forgot-password.component'
          ).then(m => m.ForgotPasswordComponent),
      },
      {
        path: 'reset-password',
        loadComponent: () =>
          import(
            './features/auth/reset-password/reset-password.component'
          ).then(m => m.ResetPasswordComponent),
      },
      {
        path: 'contact-admin',
        loadComponent: () =>
          import('./features/auth/contact-admin/contact-admin.component').then(
            m => m.ContactAdminComponent
          ),
      },
      // Not lazy loaded: without a connection it could not be downloaded
      { path: 'service-unavailable', component: ServiceUnavailableComponent },
    ],
  },
  {
    path: 'private',
    component: PrivateLayoutComponent,
    canActivate: [authGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },

      // 🏠 Workspace
      { path: 'dashboard', component: DashboardComponent },
      { path: 'tasks', component: TaskListComponent },
      { path: 'notifications', component: NotificationCenterComponent },
      { path: 'notifications/:id', component: NotificationDetailComponent },
      { path: 'approvals', component: ApprovalListComponent },
      { path: 'approvals/:id', component: ContractApprovalDetailComponent },
      { path: 'leave', component: LeaveListComponent },
      { path: 'leave-approvals', component: LeaveApprovalListComponent },
      { path: 'leave-search', component: LeaveSearchComponent },
      { path: 'my-details', component: MyDetailsComponent },
      { path: 'security', component: SecurityComponent },

      // 👥 HR Management
      { path: 'employees', component: EmployeeListComponent },
      { path: 'employees/:id', component: EmployeeDetailComponent },
      {
        path: 'employees/:id/hierarchy',
        component: EmployeeHierarchyComponent,
      },
      { path: 'departments', component: DepartmentListComponent },
      { path: 'positions', component: PositionListComponent },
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
      { path: 'onboarding', component: OnboardingListComponent },
      { path: 'contact-changes', component: ContactChangeListComponent },

      // 📄 Contract Management
      { path: 'contracts', component: ContractListComponent },
      { path: 'contracts/:id', component: ContractDetailComponent },
      { path: 'contract-approvals', component: ContractApprovalListComponent },
      {
        path: 'contract-approvals/:id',
        component: ContractApprovalDetailComponent,
      },
      { path: 'contract-templates', component: ContractTemplateListComponent },
      { path: 'contract-reminders', component: ContractReminderListComponent },

      // 📁 Document Center
      { path: 'identity-documents', component: IdentityDocumentListComponent },
      { path: 'education', component: EducationListComponent },
      { path: 'certifications', component: CertificationListComponent },

      // ⚙️ System Management
      { path: 'users', component: UserListComponent },
      { path: 'roles', component: RoleListComponent },
      { path: 'permissions', component: PermissionListComponent },
      { path: 'data-retention', component: DataRetentionListComponent },
      { path: 'settings', component: CompanySettingsComponent },

      // 📊 Monitoring & Audit
      { path: 'audit-logs', component: AuditLogListComponent },
      { path: 'system-monitor', component: SystemMonitorComponent },
    ],
  },
  // An unknown address would show an empty page
  { path: '**', redirectTo: 'private' },
];
