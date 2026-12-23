import { Routes } from '@angular/router';
import { authGuard, guestGuard, weddingPermissionGuard } from './core/auth/auth.guards';

/** Top-level route table separating guest auth screens, personal account, wedding hub, and workspace routes. */
export const routes: Routes = [
  // Public auth routes redirect authenticated users away to /weddings.
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login/login').then((m) => m.LoginComponent),
    canActivate: [guestGuard],
  },
  {
    path: 'register',
    loadComponent: () =>
      import('./features/auth/register/register').then((m) => m.RegisterComponent),
    canActivate: [guestGuard],
  },
  {
    path: 'forgot-password',
    loadComponent: () =>
      import('./features/auth/forgot-password/forgot-password').then(
        (m) => m.ForgotPasswordComponent,
      ),
    canActivate: [guestGuard],
  },
  {
    path: 'reset-password',
    loadComponent: () =>
      import('./features/auth/reset-password/reset-password').then((m) => m.ResetPasswordComponent),
    canActivate: [guestGuard],
  },
  {
    path: 'invite',
    loadComponent: () =>
      import('./features/auth/invite-accept/invite-accept').then((m) => m.InviteAcceptComponent),
  },
  {
    path: 'join',
    loadComponent: () =>
      import('./features/auth/join-link/join-link').then((m) => m.JoinLinkComponent),
  },
  {
    path: 'confirm/:code',
    loadComponent: () =>
      import('./features/guests/components/public-confirm/public-confirm').then(
        (m) => m.PublicConfirmComponent,
      ),
  },
  {
    path: 'account',
    loadComponent: () => import('./features/account/account').then((m) => m.AccountComponent),
    canActivate: [authGuard],
  },
  {
    path: 'weddings',
    loadComponent: () =>
      import('./features/wedding/components/wedding-hub/wedding-hub').then(
        (m) => m.WeddingHubComponent,
      ),
    canActivate: [authGuard],
  },
  // Workspace shell loads the active wedding context from :weddingId for child feature views.
  {
    path: 'weddings/:weddingId',
    loadComponent: () =>
      import('./features/wedding/components/wedding-shell/wedding-shell').then(
        (m) => m.WeddingShellComponent,
      ),
    canActivate: [authGuard],
    children: [
      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'overview',
      },
      {
        path: 'overview',
        loadComponent: () =>
          import('./features/wedding/components/wedding-overview/wedding-overview').then(
            (m) => m.WeddingOverviewComponent,
          ),
      },
      {
        path: 'tasks',
        loadComponent: () =>
          import('./features/wedding-tasks/wedding-task-manager').then((m) => m.WeddingTaskManager),
      },
      {
        path: 'suppliers',
        loadComponent: () =>
          import('./features/suppliers/components/supplier-manager/supplier-manager').then(
            (m) => m.SupplierManagerComponent,
          ),
      },
      {
        path: 'suppliers/:supplierId',
        loadComponent: () =>
          import('./features/suppliers/components/supplier-detail/supplier-detail').then(
            (m) => m.SupplierDetailComponent,
          ),
      },
      {
        path: 'people',
        loadComponent: () =>
          import('./features/wedding/components/wedding-people/wedding-people').then(
            (m) => m.WeddingPeopleComponent,
          ),
      },
      {
        path: 'guests',
        loadComponent: () =>
          import('./features/guests/components/wedding-guests/wedding-guests').then(
            (m) => m.WeddingGuestsComponent,
          ),
        canActivate: [weddingPermissionGuard('ViewGuests')],
      },
      {
        path: 'gallery',
        loadComponent: () =>
          import('./features/wedding/components/wedding-gallery/wedding-gallery').then(
            (m) => m.WeddingGalleryComponent,
          ),
      },
      {
        path: 'budget',
        loadComponent: () =>
          import('./features/wedding/components/wedding-budget/wedding-budget').then(
            (m) => m.WeddingBudgetComponent,
          ),
        // Member role lacks ManageBudget and is redirected to overview by this guard.
        canActivate: [weddingPermissionGuard('ManageBudget')],
      },
      {
        path: 'settings',
        loadComponent: () =>
          import('./features/wedding/components/wedding-settings/wedding-settings').then(
            (m) => m.WeddingSettingsComponent,
          ),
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
