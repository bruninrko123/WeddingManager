import { ChangeDetectorRef, Component, DestroyRef, OnInit, computed, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { distinctUntilChanged, map, switchMap } from 'rxjs';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../../services/wedding-context.service';

@Component({
  selector: 'app-wedding-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './wedding-shell.html',
  styleUrl: './wedding-shell.css',
})
export class WeddingShellComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  isMobileMenuOpen = false;

  readonly canManageBudget = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageBudget'),
  );

  ngOnInit(): void {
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

  onSwitchWedding(event: Event): void {
    const select = event.target as HTMLSelectElement;
    if (select.value) {
      this.isMobileMenuOpen = false;
      void this.router.navigate(['/weddings', select.value, 'overview']);
    }
  }

  closeMobileMenu(): void {
    this.isMobileMenuOpen = false;
  }

  signOut(): void {
    this.weddingContext.clear();
    this.authService.logout(true);
  }
}
