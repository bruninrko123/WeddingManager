import { Routes } from '@angular/router';
import { authGuard, guestGuard, weddingPermissionGuard } from './core/auth/auth.guards';
import { AccountComponent } from './features/account/account';
import { ForgotPasswordComponent } from './features/auth/forgot-password/forgot-password';
import { InviteAcceptComponent } from './features/auth/invite-accept/invite-accept';
import { LoginComponent } from './features/auth/login/login';
import { RegisterComponent } from './features/auth/register/register';
import { ResetPasswordComponent } from './features/auth/reset-password/reset-password';
import { SupplierDetailComponent } from './features/suppliers/components/supplier-detail/supplier-detail';
import { SupplierManagerComponent } from './features/suppliers/components/supplier-manager/supplier-manager';
import { WeddingBudgetComponent } from './features/wedding/components/wedding-budget/wedding-budget';
import { WeddingGalleryComponent } from './features/wedding/components/wedding-gallery/wedding-gallery';
import { WeddingHubComponent } from './features/wedding/components/wedding-hub/wedding-hub';
import { WeddingOverviewComponent } from './features/wedding/components/wedding-overview/wedding-overview';
import { WeddingPeopleComponent } from './features/wedding/components/wedding-people/wedding-people';
import { WeddingSettingsComponent } from './features/wedding/components/wedding-settings/wedding-settings';
import { WeddingShellComponent } from './features/wedding/components/wedding-shell/wedding-shell';
import { WeddingTaskManager } from './features/wedding-tasks/wedding-task-manager';

/** Top-level route table separating guest auth screens, personal account, wedding hub, and workspace routes. */
export const routes: Routes = [
  // Public auth routes redirect authenticated users away to /weddings.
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
    path: 'forgot-password',
    component: ForgotPasswordComponent,
    canActivate: [guestGuard],
  },
  {
    path: 'reset-password',
    component: ResetPasswordComponent,
    canActivate: [guestGuard],
  },
  {
    path: 'invite',
    component: InviteAcceptComponent,
  },
  {
    path: 'account',
    component: AccountComponent,
    canActivate: [authGuard],
  },
  {
    path: 'weddings',
    component: WeddingHubComponent,
    canActivate: [authGuard],
  },
  // Workspace shell loads the active wedding context from :weddingId for child feature views.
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
        path: 'suppliers/:supplierId',
        component: SupplierDetailComponent,
      },
      {
        path: 'people',
        component: WeddingPeopleComponent,
      },
      {
        path: 'gallery',
        component: WeddingGalleryComponent,
      },
      {
        path: 'budget',
        component: WeddingBudgetComponent,
        // Member role lacks ManageBudget and is redirected to overview by this guard.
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
