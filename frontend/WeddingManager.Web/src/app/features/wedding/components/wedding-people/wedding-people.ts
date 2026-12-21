import { ChangeDetectorRef, Component, computed, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { WeddingInvitation } from '../../models/wedding-invitation';
import { WeddingJoinRequest, WeddingShareLink } from '../../models/wedding-join-link';
import { WeddingMember } from '../../models/wedding-member';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingInvitationService } from '../../services/wedding-invitation';
import { WeddingJoinLinkService } from '../../services/wedding-join-link';
import { WeddingMemberService } from '../../services/wedding-member';

export interface InviteLinkBanner {
  email: string;
  role: WeddingRole;
  inviteUrl: string;
  emailDelivered: boolean;
}

/**
 * Collaborator directory (`/weddings/:weddingId/people`) with Owner-only shareable invite links
 * and join-request approvals, email-locked invitations, and Owner/Partner role management.
 */
@Component({
  selector: 'app-wedding-people',
  imports: [LocalDatePipe, TranslatePipe, ReactiveFormsModule, UserAvatarComponent],
  templateUrl: './wedding-people.html',
  styleUrl: './wedding-people.css',
})
export class WeddingPeopleComponent {
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly i18n = inject(I18nService);
  private readonly authService = inject(AuthService);
  private readonly memberService = inject(WeddingMemberService);
  private readonly invitationService = inject(WeddingInvitationService);
  private readonly joinLinkService = inject(WeddingJoinLinkService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly members = signal<WeddingMember[]>([]);
  readonly pendingInvitations = signal<WeddingInvitation[]>([]);
  readonly shareLink = signal<WeddingShareLink | null>(null);
  readonly joinRequests = signal<WeddingJoinRequest[]>([]);
  readonly selectedRequestRoles = signal<Record<string, WeddingRole>>({});
  readonly isLoadingMembers = signal(false);
  readonly isLoadingInvitations = signal(false);
  readonly isLoadingShareLink = signal(false);
  readonly isUpdatingShareLink = signal(false);
  readonly isLoadingJoinRequests = signal(false);
  readonly approvingRequestId = signal<string | null>(null);
  readonly rejectingRequestId = signal<string | null>(null);
  readonly copiedShareUrl = signal(false);
  readonly memberError = signal('');
  readonly memberNotice = signal('');
  readonly isInviting = signal(false);
  readonly resendingId = signal<string | null>(null);
  readonly revokingId = signal<string | null>(null);
  readonly confirmingRemoveId = signal<string | null>(null);
  readonly inviteLinkBanner = signal<InviteLinkBanner | null>(null);
  readonly copiedInviteUrl = signal(false);

  readonly WeddingRole = WeddingRole;

  readonly isOwner = computed(
    () => this.weddingContext.currentUserRole() === WeddingRole.Owner,
  );
  readonly canManageMembers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageMembers'),
  );
  readonly assignableRoles = computed(() =>
    this.permissionService.getAssignableRoles(this.weddingContext.currentUserRole()),
  );
  readonly ownerCount = computed(
    () => this.members().filter((m) => m.role === WeddingRole.Owner).length,
  );

  readonly inviteForm = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email],
    }),
    role: new FormControl<WeddingRole>(WeddingRole.Member, { nonNullable: true }),
  });

  constructor() {
    effect(() => {
      const wedding = this.weddingContext.activeWedding();
      if (!wedding) return;
      const defaultRole = this.assignableRoles().includes(WeddingRole.Member)
        ? WeddingRole.Member
        : (this.assignableRoles()[0] ?? WeddingRole.Member);
      this.inviteForm.controls.role.setValue(defaultRole);
      this.inviteLinkBanner.set(null);
      this.copiedShareUrl.set(false);
      this.loadMembers(wedding.id);
      if (this.canManageMembers()) {
        this.loadPendingInvitations(wedding.id);
      } else {
        this.pendingInvitations.set([]);
      }
      if (this.isOwner()) {
        this.loadShareLink(wedding.id);
        this.loadJoinRequests(wedding.id);
      } else {
        this.shareLink.set(null);
        this.joinRequests.set([]);
        this.selectedRequestRoles.set({});
      }
    });
  }

  /** Creates an email-locked wedding invitation and surfaces a copyable invite link. */
  inviteMember(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.canManageMembers()) return;

    if (this.inviteForm.invalid) {
      this.inviteForm.markAllAsTouched();
      return;
    }

    const raw = this.inviteForm.getRawValue();
    this.isInviting.set(true);
    this.memberError.set('');
    this.memberNotice.set('');
    this.copiedInviteUrl.set(false);

    this.invitationService
      .createInvitation(weddingId, {
        email: raw.email.trim(),
        role: Number(raw.role) as WeddingRole,
      })
      .subscribe({
        next: (invitation) => {
          this.isInviting.set(false);
          this.pendingInvitations.update((list) => [invitation, ...list]);
          this.inviteForm.controls.email.setValue('');
          this.inviteForm.controls.email.markAsUntouched();
          if (invitation.inviteUrl) {
            this.inviteLinkBanner.set({
              email: invitation.email,
              role: invitation.role,
              inviteUrl: invitation.inviteUrl,
              emailDelivered: invitation.emailDelivered !== false,
            });
          } else {
            this.memberNotice.set(
              this.i18n.t('people.inviteCreatedFallbackNotice', { email: invitation.email }),
            );
          }
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isInviting.set(false);
          this.memberError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'people.inviteError'),
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Rotates an invitation token, sends a fresh email, and updates the copyable link banner. */
  resendInvitation(invitation: WeddingInvitation): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.canManageInvitation(invitation)) return;

    this.resendingId.set(invitation.id);
    this.memberError.set('');
    this.memberNotice.set('');
    this.copiedInviteUrl.set(false);

    this.invitationService.resendInvitation(weddingId, invitation.id).subscribe({
      next: (updated) => {
        this.resendingId.set(null);
        this.pendingInvitations.update((list) =>
          list.map((item) => (item.id === updated.id ? updated : item)),
        );
        if (updated.inviteUrl) {
          this.inviteLinkBanner.set({
            email: updated.email,
            role: updated.role,
            inviteUrl: updated.inviteUrl,
            emailDelivered: updated.emailDelivered !== false,
          });
        } else {
          this.memberNotice.set(
            this.i18n.t('people.resendNotice', { email: updated.email }),
          );
        }
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.resendingId.set(null);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.resendError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Revokes a pending invitation so its link can no longer be accepted. */
  revokeInvitation(invitation: WeddingInvitation): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.canManageInvitation(invitation)) return;

    this.revokingId.set(invitation.id);
    this.memberError.set('');
    this.memberNotice.set('');

    this.invitationService.revokeInvitation(weddingId, invitation.id).subscribe({
      next: () => {
        this.revokingId.set(null);
        this.pendingInvitations.update((list) => list.filter((item) => item.id !== invitation.id));
        if (this.inviteLinkBanner()?.email === invitation.email) {
          this.inviteLinkBanner.set(null);
        }
        this.memberNotice.set(
          this.i18n.t('people.revokeNotice', { email: invitation.email }),
        );
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.revokingId.set(null);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.revokeError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Copies the generated invite link to the clipboard. */
  async copyInviteLink(url: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(url);
      this.copiedInviteUrl.set(true);
      this.changeDetector.markForCheck();
    } catch {
      this.memberError.set(this.i18n.t('people.copyFailed'));
      this.changeDetector.markForCheck();
    }
  }

  dismissInviteLinkBanner(): void {
    this.inviteLinkBanner.set(null);
    this.copiedInviteUrl.set(false);
  }

  canManageInvitation(invitation: WeddingInvitation): boolean {
    if (!this.canManageMembers()) return false;
    return this.permissionService.canManageTargetRole(
      this.weddingContext.currentUserRole(),
      invitation.role,
    );
  }

  /** Returns true if the current user can change or remove `member` per role hierarchy. */
  canEditMember(member: WeddingMember): boolean {
    if (!this.canManageMembers()) return false;
    return this.permissionService.canManageTargetRole(
      this.weddingContext.currentUserRole(),
      member.role,
    );
  }

  /** Flags the sole remaining Owner so the UI blocks demotion/removal. */
  isLastOwner(member: WeddingMember): boolean {
    return member.role === WeddingRole.Owner && this.ownerCount() <= 1;
  }

  /** Identifies whether a member card represents the signed-in user. */
  isCurrentUser(member: WeddingMember): boolean {
    return this.authService.currentUser()?.id === member.userId;
  }

  /** Persists a role dropdown change, reverting the `<select>` value if the API rejects it. */
  onRoleChange(member: WeddingMember, event: Event): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    const select = event.target as HTMLSelectElement;
    const nextRole = Number(select.value) as WeddingRole;
    if (nextRole === member.role) return;

    this.memberError.set('');
    this.memberNotice.set('');
    this.memberService.updateMemberRole(weddingId, member.userId, { role: nextRole }).subscribe({
      next: (updated) => {
        this.members.update((list) =>
          list.map((item) => (item.userId === updated.userId ? updated : item)),
        );
        if (this.isCurrentUser(updated)) {
          this.weddingContext.refreshActiveWedding().subscribe();
        }
        this.memberNotice.set(this.i18n.t('people.roleUpdatedNotice', { name: updated.name }));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        select.value = String(member.role);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.roleUpdateError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Removes a member from the wedding, exiting to `/weddings` if the user removed themselves. */
  removeMember(member: WeddingMember): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.memberError.set('');
    this.memberNotice.set('');
    this.memberService.removeMember(weddingId, member.userId).subscribe({
      next: () => {
        this.confirmingRemoveId.set(null);
        this.members.update((list) => list.filter((item) => item.userId !== member.userId));
        if (this.isCurrentUser(member)) {
          void this.router.navigate(['/weddings']);
          return;
        }
        this.memberNotice.set(this.i18n.t('people.removedNotice', { name: member.name }));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.confirmingRemoveId.set(null);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.removeError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Enables or rotates the wedding's reusable shareable invite link (Owner only). */
  enableOrRotateShareLink(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.isOwner() || this.isUpdatingShareLink()) return;

    this.isUpdatingShareLink.set(true);
    this.copiedShareUrl.set(false);
    this.memberError.set('');
    this.memberNotice.set('');

    this.joinLinkService.enableOrRotateShareLink(weddingId).subscribe({
      next: (link) => {
        this.shareLink.set(link);
        this.isUpdatingShareLink.set(false);
        this.memberNotice.set(this.i18n.t('people.shareLinkEnabledNotice'));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isUpdatingShareLink.set(false);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.shareLinkEnableError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Disables and clears the wedding's reusable shareable invite link (Owner only). */
  disableShareLink(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.isOwner() || this.isUpdatingShareLink()) return;

    this.isUpdatingShareLink.set(true);
    this.copiedShareUrl.set(false);
    this.memberError.set('');
    this.memberNotice.set('');

    this.joinLinkService.disableShareLink(weddingId).subscribe({
      next: () => {
        this.shareLink.set({
          weddingId,
          isEnabled: false,
          shareUrl: null,
          updatedAt: new Date().toISOString(),
        });
        this.isUpdatingShareLink.set(false);
        this.memberNotice.set(this.i18n.t('people.shareLinkDisabledNotice'));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isUpdatingShareLink.set(false);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.shareLinkDisableError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Copies the active shareable invite link to the clipboard. */
  async copyShareLink(url: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(url);
      this.copiedShareUrl.set(true);
      this.changeDetector.markForCheck();
    } catch {
      this.memberError.set(this.i18n.t('people.copyFailed'));
      this.changeDetector.markForCheck();
    }
  }

  getSelectedRequestRole(requestId: string): WeddingRole {
    return this.selectedRequestRoles()[requestId] ?? WeddingRole.Member;
  }

  onRequestRoleChange(requestId: string, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const role = Number(select.value) as WeddingRole;
    this.selectedRequestRoles.update((map) => ({ ...map, [requestId]: role }));
  }

  /** Approves a pending join request with the selected role and updates the directory live. */
  approveJoinRequest(request: WeddingJoinRequest): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.isOwner() || this.approvingRequestId() === request.id) return;

    const role = this.getSelectedRequestRole(request.id);
    this.approvingRequestId.set(request.id);
    this.memberError.set('');
    this.memberNotice.set('');

    this.joinLinkService.approveJoinRequest(weddingId, request.id, { role }).subscribe({
      next: (newMember) => {
        this.approvingRequestId.set(null);
        this.joinRequests.update((list) => list.filter((item) => item.id !== request.id));
        this.selectedRequestRoles.update((map) => {
          const next = { ...map };
          delete next[request.id];
          return next;
        });
        this.members.update((list) =>
          [...list.filter((m) => m.userId !== newMember.userId), newMember].sort(
            (a, b) => a.role - b.role || a.joinedAt.localeCompare(b.joinedAt),
          ),
        );
        this.memberNotice.set(
          this.i18n.t('people.approveNotice', {
            name: newMember.name,
            role: this.permissionService.getRoleLabel(newMember.role),
          }),
        );
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.approvingRequestId.set(null);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.approveError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Rejects a pending join request without granting any access. */
  rejectJoinRequest(request: WeddingJoinRequest): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || !this.isOwner() || this.rejectingRequestId() === request.id) return;

    this.rejectingRequestId.set(request.id);
    this.memberError.set('');
    this.memberNotice.set('');

    this.joinLinkService.rejectJoinRequest(weddingId, request.id).subscribe({
      next: () => {
        this.rejectingRequestId.set(null);
        this.joinRequests.update((list) => list.filter((item) => item.id !== request.id));
        this.selectedRequestRoles.update((map) => {
          const next = { ...map };
          delete next[request.id];
          return next;
        });
        this.memberNotice.set(this.i18n.t('people.rejectNotice'));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.rejectingRequestId.set(null);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.rejectError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadShareLink(weddingId: string): void {
    this.isLoadingShareLink.set(true);
    this.joinLinkService.getShareLink(weddingId).subscribe({
      next: (link) => {
        this.shareLink.set(link);
        this.isLoadingShareLink.set(false);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isLoadingShareLink.set(false);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.loadShareLinkError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadJoinRequests(weddingId: string): void {
    this.isLoadingJoinRequests.set(true);
    this.joinLinkService.getPendingJoinRequests(weddingId).subscribe({
      next: (requests) => {
        this.joinRequests.set(requests);
        this.isLoadingJoinRequests.set(false);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isLoadingJoinRequests.set(false);
        this.memberError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'people.loadJoinRequestsError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadMembers(weddingId: string): void {
    this.isLoadingMembers.set(true);
    this.memberError.set('');
    this.memberService.getMembers(weddingId).subscribe({
      next: (members) => {
        this.members.set(members);
        this.isLoadingMembers.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingMembers.set(false);
        this.memberError.set(this.i18n.t('people.loadMembersError'));
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadPendingInvitations(weddingId: string): void {
    this.isLoadingInvitations.set(true);
    this.invitationService.getPendingInvitations(weddingId).subscribe({
      next: (invitations) => {
        this.pendingInvitations.set(invitations);
        this.isLoadingInvitations.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingInvitations.set(false);
        this.changeDetector.markForCheck();
      },
    });
  }
}
