import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map, of } from 'rxjs';
import { WeddingContextService } from '../../features/wedding/services/wedding-context.service';
import { WeddingPermission } from './auth.models';
import { AuthService } from './auth.service';
import { WeddingPermissionService } from './wedding-permission.service';

/** Redirects unauthenticated users to `/login`. */
export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);
  if (authService.isAuthenticated()) {
    return true;
  }
  return router.createUrlTree(['/login']);
};

/** Prevents already signed-in users from visiting `/login` or `/register`. */
export const guestGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);
  if (!authService.isAuthenticated()) {
    return true;
  }
  return router.createUrlTree(['/weddings']);
};

/**
 * Route guard factory requiring a specific `WeddingPermission` for the active wedding.
 * Redirects unauthorized users back to that wedding's `overview` route.
 */
export function weddingPermissionGuard(permission: WeddingPermission): CanActivateFn {
  return (route) => {
    const weddingContext = inject(WeddingContextService);
    const permissionService = inject(WeddingPermissionService);
    const router = inject(Router);

    // Child routes (e.g. budget) read :weddingId from their parent WeddingShell route.
    const weddingId =
      route.paramMap.get('weddingId') ?? route.parent?.paramMap.get('weddingId') ?? '';

    // Reuse the already-loaded active wedding when navigating inside the workspace.
    const active = weddingContext.activeWedding();
    if (active && (!weddingId || active.id === weddingId)) {
      if (permissionService.hasPermission(active.currentUserRole, permission)) {
        return true;
      }
      return router.createUrlTree(['/weddings', active.id, 'overview']);
    }

    if (!weddingId) {
      return router.createUrlTree(['/weddings']);
    }

    // On deep-links/page reloads, fetch the wedding first so we know the user's role.
    return weddingContext.loadActiveWedding(weddingId).pipe(
      map((wedding) => {
        if (!wedding) {
          return router.createUrlTree(['/weddings']);
        }
        if (permissionService.hasPermission(wedding.currentUserRole, permission)) {
          return true;
        }
        return router.createUrlTree(['/weddings', wedding.id, 'overview']);
      }),
    );
  };
}
