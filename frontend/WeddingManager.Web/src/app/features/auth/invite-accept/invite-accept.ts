import { ChangeDetectorRef, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../core/auth/wedding-permission.service';
import { extractLocalizedApiErrorMessage } from '../../../core/errors/api-error';
import { I18nService } from '../../../core/i18n/i18n.service';
import { normalizeLanguage } from '../../../core/i18n/i18n.types';
import { LocalDatePipe } from '../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher';
import { InvitationPreview } from '../../wedding/models/wedding-invitation';
import { WeddingInvitationService } from '../../wedding/services/wedding-invitation';

/**
 * Mixed-state invitation acceptance route (`/invite?token=...`) supporting logged-out,
 * email-matched, email-mismatched, and expired/revoked/accepted states.
 */
@Component({
  selector: 'app-invite-accept',
  imports: [LocalDatePipe, TranslatePipe, LanguageSwitcherComponent, RouterLink],
  templateUrl: './invite-accept.html',
  styleUrl: './invite-accept.css',
})
export class InviteAcceptComponent {
  readonly authService = inject(AuthService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly i18n = inject(I18nService);
  private readonly invitationService = inject(WeddingInvitationService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly token = this.route.snapshot.queryParamMap.get('token')?.trim() ?? '';
  private readonly explicitLang = normalizeLanguage(this.route.snapshot.queryParamMap.get('lang'));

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
    if (this.explicitLang) {
      void this.i18n.applyDefaultLanguageIfGuestUnset(this.explicitLang);
    }

    if (!this.token) {
      this.isLoading.set(false);
      this.loadError.set(this.i18n.t('invite.missingToken'));
      return;
    }

    this.invitationService.previewInvitation(this.token).subscribe({
      next: (data) => {
        void this.i18n.applyDefaultLanguageIfGuestUnset(this.explicitLang ?? data.defaultLanguage);
        this.preview.set(data);
        this.isLoading.set(false);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isLoading.set(false);
        this.loadError.set(extractLocalizedApiErrorMessage(err, this.i18n, 'invite.loadError'));
        this.changeDetector.markForCheck();
      },
    });
  }

  getStatusLabel(status: string): string {
    switch (status) {
      case 'Accepted':
        return this.i18n.t('invite.statusAccepted');
      case 'Revoked':
        return this.i18n.t('invite.statusRevoked');
      case 'Expired':
        return this.i18n.t('invite.statusExpired');
      default:
        return status.toUpperCase();
    }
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
        this.acceptError.set(extractLocalizedApiErrorMessage(err, this.i18n, 'invite.acceptError'));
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
