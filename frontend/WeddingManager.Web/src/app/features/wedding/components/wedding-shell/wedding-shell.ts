import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  HostListener,
  OnInit,
  computed,
  inject,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { catchError, distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { UserAvatarService } from '../../../../core/account/user-avatar.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../../../shared/components/language-switcher/language-switcher';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { WeddingTaskService } from '../../../wedding-tasks/services/wedding-task';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingImageService } from '../../services/wedding-image';

/**
 * Left-sidebar workspace layout (~232px) hosting all nested `/weddings/:weddingId/*` feature routes.
 */
@Component({
  selector: 'app-wedding-shell',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    UserAvatarComponent,
    LanguageSwitcherComponent,
    TranslatePipe,
  ],
  templateUrl: './wedding-shell.html',
  styleUrl: './wedding-shell.css',
})
export class WeddingShellComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly avatarService = inject(UserAvatarService);
  private readonly taskService = inject(WeddingTaskService);
  private readonly imageService = inject(WeddingImageService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  isMobileMenuOpen = false;

  // Hides the Budget nav link for Members who lack ManageBudget permission.
  readonly canManageBudget = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageBudget'),
  );

  readonly canViewGuests = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ViewGuests'),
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
        switchMap((weddingId) => {
          this.weddingContext.setOpenTaskCount(null);
          return this.weddingContext.loadActiveWedding(weddingId);
        }),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((wedding) => {
        this.isMobileMenuOpen = false;
        if (wedding) {
          this.refreshOpenTaskBadge(wedding.id);
        }
        this.changeDetector.markForCheck();
      });
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isMobileMenuOpen) {
      this.isMobileMenuOpen = false;
    }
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
    this.imageService.clearAll();
    this.authService.logout(true);
  }

  private refreshOpenTaskBadge(weddingId: string): void {
    this.taskService
      .getTasks(weddingId)
      .pipe(
        catchError(() => of(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((tasks) => {
        if (tasks && this.weddingContext.activeWeddingId() === weddingId) {
          this.weddingContext.setOpenTaskCount(tasks.filter((t) => !t.isCompleted).length);
          this.changeDetector.markForCheck();
        }
      });
  }
}
