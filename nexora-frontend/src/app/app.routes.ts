import { Routes } from '@angular/router';
import { MainLayoutComponent } from './layout/main-layout/main-layout.component';
import { authGuard } from './core/guards/auth.guard';
import { adminGuard } from './core/guards/admin.guard';

export const routes: Routes = [
  {
    path: '',
    component: MainLayoutComponent,
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/products/product-list/product-list.component').then(
            (m) => m.ProductListComponent
          )
      },
      {
        path: 'profile',
        canActivate: [authGuard],
        loadComponent: () =>
          import('./features/profile/profile.component').then(
            (m) => m.ProfileComponent
          )
      },      {
        path: 'orders',
        canActivate: [authGuard],
        loadComponent: () =>
          import('./features/orders/order-management/order-management.component').then(
            (m) => m.OrderManagementComponent
          )
      },      {
        path: 'admin/reports',
        canActivate: [authGuard, adminGuard],
        loadComponent: () =>
          import('./features/reports/reports.component').then(
            (m) => m.ReportsComponent
          )
      },
      {        path: 'admin/payments',
        canActivate: [authGuard, adminGuard],
        loadComponent: () =>
          import('./features/payments/payment-management/payment-management.component').then(
            (m) => m.PaymentManagementComponent
          )
      },      {
        path: 'admin/overview',
        canActivate: [authGuard, adminGuard],
        loadComponent: () =>
          import('./features/admin-overview/admin-overview.component').then(
            (m) => m.AdminOverviewComponent
          )
      },      {
        path: 'admin/customers',
        canActivate: [authGuard, adminGuard],
        loadComponent: () =>
          import('./features/customers/customer-management/customer-management.component').then(
            (m) => m.CustomerManagementComponent
          )
      },      {
        path: 'admin/products',
        canActivate: [authGuard, adminGuard],
        loadComponent: () =>
          import('./features/products/product-management/product-management.component').then(
            (m) => m.ProductManagementComponent
          )
      },      {
        path: 'products/:id',
        loadComponent: () =>
          import('./features/products/product-detail/product-detail.component').then(
            (m) => m.ProductDetailComponent
          )
      }
    ]
  },
  {
    path: 'auth',
    children: [
      {
        path: 'login',
        loadComponent: () =>
          import('./features/auth/login/login.component').then((m) => m.LoginComponent)
      },
      {
        path: 'register',
        loadComponent: () =>
          import('./features/auth/register/register.component').then((m) => m.RegisterComponent)
      },
      {
        path: 'verify-email',
        loadComponent: () =>
          import('./features/auth/verify-email/verify-email.component').then(
            (m) => m.VerifyEmailComponent
          )
      },
      {
        path: 'forgot-password',
        loadComponent: () =>
          import('./features/auth/forgot-password/forgot-password.component').then(
            (m) => m.ForgotPasswordComponent
          )
      },
      { path: '', redirectTo: 'login', pathMatch: 'full' }
    ]
  },
  { path: '**', redirectTo: '' }
];
