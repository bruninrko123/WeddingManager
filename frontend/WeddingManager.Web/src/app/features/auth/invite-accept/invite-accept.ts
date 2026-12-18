import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../core/auth/wedding-permission.service';
import { InvitationPreview } from '../../wedding/models/wedding-invitation';
import { WeddingInvitationService } from '../../wedding/services/wedding-invitation';

/**
 * Mixed-state invitation acceptance route (`/invite?token=...`) supporting logged-out,
 * email-matched, email-mismatched, and expired/revoked/accepted states.
 */
@Component({
  selector: 'app-invite-accept',
  imports: [DatePipe, RouterLink],
  templateUrl: './invite-accept.html',
  styleUrl: './invite-accept.css',
})
export class InviteAcceptComponent {
  readonly authService = inject(AuthService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly invitationService = inject(WeddingInvitationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly token = this.route.snapshot.queryParamMap.get('token')?.trim() ?? '';

  readonly isLoading = signal(true);
  readonly isAccepting = signal(false);
  readonly preview = signal<InvitationPreview | null>(null);
  readonly loadError = signal('');
  readonly acceptError = signal('');

  readonly isEmailMatched = computed(() => {
    const user = this.authService.currentUser();
    const inv = this.preview();
    if (!user || !inv) return false;
    return user.email.trim().toLowerCase() === inv.invitedEmail.trim().toLowerCase();
  });

  constructor() {
    if (!this.token) {
      this.isLoading.set(false);
      this.loadError.set('This invitation link is missing a token.');
      return;
    }

    this.invitationService.previewInvitation(this.token).subscribe({
      next: (data) => {
        this.preview.set(data);
        this.isLoading.set(false);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isLoading.set(false);
        if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
          this.loadError.set(err.error);
        } else {
          this.loadError.set('This invitation link could not be found.');
        }
        this.changeDetector.markForCheck();
      },
    });
  }

  acceptInvitation(): void {
    if (!this.token || this.isAccepting()) return;

    this.isAccepting.set(true);
    this.acceptError.set('');

    this.invitationService.acceptInvitation(this.token).subscribe({
      next: (res) => {
        this.isAccepting.set(false);
        void this.router.navigate(['/weddings', res.weddingId, 'overview']);
      },
      error: (err: unknown) => {
        this.isAccepting.set(false);
        if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
          this.acceptError.set(err.error);
        } else {
          this.acceptError.set('We could not accept this invitation right now.');
        }
        this.changeDetector.markForCheck();
      },
    });
  }

  switchAccount(): void {
    this.acceptError.set('');
    this.authService.logout(false);
    this.changeDetector.markForCheck();
  }
}
