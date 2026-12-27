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
import { ContractDetailComponent } from './features/contracts/contract-detail/contract-detail.component';
import { ContractListComponent } from './features/contracts/contract-list/contract-list.component';
import { ContractApprovalListComponent } from './features/contract-approvals/contract-approval-list/contract-approval-list.component';
import { ContractTemplateListComponent } from './features/contract-templates/contract-template-list/contract-template-list.component';
import { ContractReminderListComponent } from './features/contract-reminders/contract-reminder-list/contract-reminder-list.component';
import { IdentityDocumentListComponent } from './features/identity-documents/identity-document-list/identity-document-list.component';
import { EducationListComponent } from './features/education/education-list/education-list.component';
import { CertificationListComponent } from './features/certifications/certification-list/certification-list.component';
import { CompanyDocumentListComponent } from './features/company-documents/company-document-list/company-document-list.component';
import { UserListComponent } from './features/users/user-list/user-list.component';
import { RoleListComponent } from './features/roles/role-list/role-list.component';
import { PermissionListComponent } from './features/permissions/permission-list/permission-list.component';
import { AuditLogListComponent } from './features/audit-logs/audit-log-list/audit-log-list.component';
import { SystemMonitorComponent } from './features/system-monitor/system-monitor/system-monitor.component';
import { SecurityAuditComponent } from './features/security-audit/security-audit/security-audit.component';
import { BackupComponent } from './features/backup-component/backup.component';
import { NotificationDemoComponent } from './features/demo/notification-demo/notification-demo.component';
import { BaseComponentsDemoComponent } from './features/demo/base-components-demo/base-components-demo.component';
import { PrivatePageContainerDemoComponent } from './features/demo/private-page-container-demo/private-page-container-demo.component';
import { BaseFormDemoComponent } from './features/demo/base-form-demo/base-form-demo.component';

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

      // 👥 HR Management
      { path: 'employees', component: EmployeeListComponent },
      { path: 'employees/:id', component: EmployeeDetailComponent },
      {
        path: 'employees/:id/hierarchy',
        component: EmployeeHierarchyComponent,
      },
      { path: 'departments', component: DepartmentListComponent },
      { path: 'positions', component: PositionListComponent },
      { path: 'onboarding', component: OnboardingListComponent },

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
      { path: 'company-documents', component: CompanyDocumentListComponent },

      // ⚙️ System Management
      { path: 'users', component: UserListComponent },
      { path: 'roles', component: RoleListComponent },
      { path: 'permissions', component: PermissionListComponent },

      // 📊 Monitoring & Audit
      { path: 'audit-logs', component: AuditLogListComponent },
      { path: 'system-monitor', component: SystemMonitorComponent },
      { path: 'security-audit', component: SecurityAuditComponent },
      { path: 'backup', component: BackupComponent },

      // 🧪 Development & Testing
      { path: 'notification-demo', component: NotificationDemoComponent },
      { path: 'base-components-demo', component: BaseComponentsDemoComponent },
      {
        path: 'private-page-container-demo',
        component: PrivatePageContainerDemoComponent,
      },
      { path: 'base-form-demo', component: BaseFormDemoComponent },
    ],
  },
];
