import { Routes } from '@angular/router';
import { authGuard } from '@core/guards/auth.guard';
import { LoginComponent } from '@features/auth/login/login.component';
import { PublicLayoutComponent } from '@layout/publicPage';
import { ServiceUnavailableComponent } from '@features/service-unavailable/service-unavailable.component';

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
    canActivate: [authGuard],
    loadChildren: () => import('./private.routes').then(m => m.PRIVATE_ROUTES),
  },
  // An unknown address would show an empty page
  { path: '**', redirectTo: 'private' },
];
