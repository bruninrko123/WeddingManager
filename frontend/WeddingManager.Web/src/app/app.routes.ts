import { Routes } from '@angular/router';
import { authGuard, guestGuard, weddingPermissionGuard } from './core/auth/auth.guards';
import { LoginComponent } from './features/auth/login/login';
import { RegisterComponent } from './features/auth/register/register';
import { SupplierManagerComponent } from './features/suppliers/components/supplier-manager/supplier-manager';
import { WeddingBudgetComponent } from './features/wedding/components/wedding-budget/wedding-budget';
import { WeddingGalleryComponent } from './features/wedding/components/wedding-gallery/wedding-gallery';
import { WeddingHubComponent } from './features/wedding/components/wedding-hub/wedding-hub';
import { WeddingOverviewComponent } from './features/wedding/components/wedding-overview/wedding-overview';
import { WeddingSettingsComponent } from './features/wedding/components/wedding-settings/wedding-settings';
import { WeddingShellComponent } from './features/wedding/components/wedding-shell/wedding-shell';
import { WeddingTaskManager } from './features/wedding-tasks/wedding-task-manager';

export const routes: Routes = [
  {
    path: 'login',
    component: LoginComponent,
    canActivate: [guestGuard],
  },
  {
    path: 'register',
    component: RegisterComponent,
    canActivate: [guestGuard],
  },
  {
    path: 'weddings',
    component: WeddingHubComponent,
    canActivate: [authGuard],
  },
  {
    path: 'weddings/:weddingId',
    component: WeddingShellComponent,
    canActivate: [authGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'overview',
      },
      {
        path: 'overview',
        component: WeddingOverviewComponent,
      },
      {
        path: 'tasks',
        component: WeddingTaskManager,
      },
      {
        path: 'suppliers',
        component: SupplierManagerComponent,
      },
      {
        path: 'gallery',
        component: WeddingGalleryComponent,
      },
      {
        path: 'budget',
        component: WeddingBudgetComponent,
        canActivate: [weddingPermissionGuard('ManageBudget')],
      },
      {
        path: 'settings',
        component: WeddingSettingsComponent,
      },
    ],
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'weddings',
  },
  {
    path: '**',
    redirectTo: 'weddings',
  },
];
