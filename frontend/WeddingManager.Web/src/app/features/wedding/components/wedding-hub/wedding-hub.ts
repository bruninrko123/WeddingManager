import { DatePipe } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { UserAvatarService } from '../../../../core/account/user-avatar.service';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { Wedding } from '../../models/wedding';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingForm } from '../wedding-form/wedding-form';

/** Landing hub displaying the user's weddings and a drawer/modal to create a new wedding. */
@Component({
  selector: 'app-wedding-hub',
  imports: [DatePipe, RouterLink, WeddingForm, UserAvatarComponent],
  templateUrl: './wedding-hub.html',
  styleUrl: './wedding-hub.css',
})
export class WeddingHubComponent implements OnInit {
  readonly authService = inject(AuthService);
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly avatarService = inject(UserAvatarService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  isCreateOpen = false;

  ngOnInit(): void {
    if (this.authService.currentUser()?.hasProfileImage === undefined) {
      this.authService.refreshMe().subscribe({ error: () => {} });
    }
    this.weddingContext.loadWeddings().subscribe({
      next: () => this.changeDetector.markForCheck(),
      error: () => this.changeDetector.markForCheck(),
    });
  }

  /** Navigates directly into the newly created wedding's overview. */
  onWeddingCreated(weddingId: string): void {
    this.isCreateOpen = false;
    void this.router.navigate(['/weddings', weddingId, 'overview']);
  }

  /** Clears wedding state and logs the user out. */
  signOut(): void {
    this.weddingContext.clear();
    this.avatarService.clearAll();
    this.authService.logout(true);
  }

  /** Formats the day countdown relative to local midnight for a wedding card. */
  getCountdownLabel(wedding: Wedding): string {
    if (!wedding.weddingDate) return 'Date to be set';
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const target = new Date(`${wedding.weddingDate}T00:00:00`);
    const diffDays = Math.round((target.getTime() - today.getTime()) / (1000 * 60 * 60 * 24));
    if (diffDays > 1) return `${diffDays} days to go`;
    if (diffDays === 1) return '1 day to go';
    if (diffDays === 0) return 'Today';
    return 'Celebrated';
  }
}
