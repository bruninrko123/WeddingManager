import { ChangeDetectorRef, Component, DestroyRef, OnInit, computed, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { distinctUntilChanged, map, switchMap } from 'rxjs';
import { UserAvatarService } from '../../../../core/account/user-avatar.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { WeddingContextService } from '../../services/wedding-context.service';

/**
 * Left-sidebar workspace layout hosting all nested `/weddings/:weddingId/*` feature routes.
 */
@Component({
  selector: 'app-wedding-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, UserAvatarComponent],
  templateUrl: './wedding-shell.html',
  styleUrl: './wedding-shell.css',
})
export class WeddingShellComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly avatarService = inject(UserAvatarService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  isMobileMenuOpen = false;

  // Hides the Budget nav link for Members who lack ManageBudget permission.
  readonly canManageBudget = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageBudget'),
  );

  ngOnInit(): void {
    if (this.authService.currentUser()?.hasProfileImage === undefined) {
      this.authService.refreshMe().subscribe({ error: () => {} });
    }

    // Sync WeddingContextService whenever :weddingId changes and collapse the mobile drawer.
    this.route.paramMap
      .pipe(
        map((params) => params.get('weddingId') ?? ''),
        distinctUntilChanged(),
        switchMap((weddingId) => this.weddingContext.loadActiveWedding(weddingId)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe(() => {
        this.isMobileMenuOpen = false;
        this.changeDetector.markForCheck();
      });
  }

  /** Navigates to the chosen wedding's overview when changed from the sidebar switcher. */
  onSwitchWedding(event: Event): void {
    const select = event.target as HTMLSelectElement;
    if (select.value) {
      this.isMobileMenuOpen = false;
      void this.router.navigate(['/weddings', select.value, 'overview']);
    }
  }

  /** Closes the responsive mobile navigation drawer. */
  closeMobileMenu(): void {
    this.isMobileMenuOpen = false;
  }

  /** Clears cached wedding state and logs the user out. */
  signOut(): void {
    this.weddingContext.clear();
    this.avatarService.clearAll();
    this.authService.logout(true);
  }
}
