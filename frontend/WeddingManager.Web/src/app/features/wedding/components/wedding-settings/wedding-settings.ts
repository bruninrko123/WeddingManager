import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, computed, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingMember } from '../../models/wedding-member';
import { WeddingService } from '../../services/wedding';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingMemberService } from '../../services/wedding-member';
import { WeddingForm } from '../wedding-form/wedding-form';

/**
 * Wedding settings workspace: edits wedding details, manages member roles, and allows Owner-only deletion.
 */
@Component({
  selector: 'app-wedding-settings',
  imports: [DatePipe, ReactiveFormsModule, WeddingForm],
  templateUrl: './wedding-settings.html',
  styleUrl: './wedding-settings.css',
})
export class WeddingSettingsComponent {
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly authService = inject(AuthService);
  private readonly memberService = inject(WeddingMemberService);
  private readonly weddingService = inject(WeddingService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly members = signal<WeddingMember[]>([]);
  readonly isLoadingMembers = signal(false);
  readonly memberError = signal('');
  readonly memberNotice = signal('');
  readonly isInviting = signal(false);
  readonly confirmingRemoveId = signal<string | null>(null);
  readonly confirmingDeleteWedding = signal(false);
  readonly isDeletingWedding = signal(false);
  readonly detailsSavedMessage = signal('');

  readonly WeddingRole = WeddingRole;

  readonly canEditDetails = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'EditWeddingDetails',
    ),
  );
  readonly canManageMembers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageMembers'),
  );
  readonly canDeleteWedding = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'DeleteWedding'),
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
    // Sync default invite role and reload members whenever the active wedding or role changes.
    effect(() => {
      const wedding = this.weddingContext.activeWedding();
      if (!wedding) return;
      const defaultRole = this.assignableRoles().includes(WeddingRole.Member)
        ? WeddingRole.Member
        : (this.assignableRoles()[0] ?? WeddingRole.Member);
      this.inviteForm.controls.role.setValue(defaultRole);
      this.loadMembers(wedding.id);
    });
  }

  /** Refreshes the active wedding context after saving wedding metadata. */
  onDetailsSaved(): void {
    this.detailsSavedMessage.set('Wedding details updated.');
    this.weddingContext.refreshActiveWedding().subscribe(() => {
      this.changeDetector.markForCheck();
    });
  }

  /** Invites an existing user to the wedding with the selected role. */
  inviteMember(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    if (this.inviteForm.invalid) {
      this.inviteForm.markAllAsTouched();
      return;
    }

    const raw = this.inviteForm.getRawValue();
    this.isInviting.set(true);
    this.memberError.set('');
    this.memberNotice.set('');

    this.memberService
      .addMember(weddingId, {
        email: raw.email.trim(),
        role: Number(raw.role) as WeddingRole,
      })
      .subscribe({
        next: (member) => {
          this.isInviting.set(false);
          this.members.update((list) => [...list, member]);
          this.inviteForm.controls.email.setValue('');
          this.memberNotice.set(`${member.name} was added as ${this.permissionService.getRoleLabel(member.role)}.`);
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isInviting.set(false);
          this.memberError.set(this.extractError(err, 'Could not add member.'));
          this.changeDetector.markForCheck();
        },
      });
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

  /** Identifies whether a member row represents the signed-in user. */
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
        // Re-fetch active wedding so permission-gated UI reflects the user's new role immediately.
        if (this.isCurrentUser(updated)) {
          this.weddingContext.refreshActiveWedding().subscribe();
        }
        this.memberNotice.set(`Updated ${updated.name}'s role.`);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        // Restore previous role in the DOM select when the server rejects the change.
        select.value = String(member.role);
        this.memberError.set(this.extractError(err, 'Could not update role.'));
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
        // Leave the workspace if the signed-in user removed themselves.
        if (this.isCurrentUser(member)) {
          void this.router.navigate(['/weddings']);
          return;
        }
        this.memberNotice.set(`${member.name} was removed from this wedding.`);
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.confirmingRemoveId.set(null);
        this.memberError.set(this.extractError(err, 'Could not remove member.'));
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Permanently deletes the active wedding and returns to the weddings hub. */
  deleteWedding(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.isDeletingWedding.set(true);
    this.weddingService.deleteWedding(weddingId).subscribe({
      next: () => {
        this.isDeletingWedding.set(false);
        this.weddingContext.clear();
        void this.router.navigate(['/weddings']);
      },
      error: (err: unknown) => {
        this.isDeletingWedding.set(false);
        this.confirmingDeleteWedding.set(false);
        this.memberError.set(this.extractError(err, 'Could not delete this wedding.'));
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
        this.memberError.set('Could not load wedding members.');
        this.changeDetector.markForCheck();
      },
    });
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse && typeof err.error === 'string' && err.error) {
      return err.error;
    }
    return fallback;
  }
}
