import {
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import {
  AgeGroup,
  AttendanceSettings,
  AttendanceStatus,
  CommitGuestImportResult,
  GuestAttendanceSummary,
  GuestCustomField,
  GuestExportFormat,
  GuestGroupResponse,
  GuestResponse,
  ResponseSource,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';
import {
  WeddingMessageContext,
  buildConfirmUrl,
  getMissingCustomFieldsForGroup,
} from '../../utils/guest-message.utils';
import { GuestGroupModalComponent } from '../guest-group-modal/guest-group-modal';
import { GuestImportModalComponent } from '../guest-import-modal/guest-import-modal';
import { MessageTemplateEditorComponent } from '../message-template-editor/message-template-editor';
import { SendInviteModalComponent } from '../send-invite-modal/send-invite-modal';

type StatusFilter = 'all' | 'confirmed' | 'pending' | 'declined';
type DeliveryFilter = 'all' | 'sent' | 'not_sent';

@Component({
  selector: 'app-wedding-guests',
  imports: [
    FormsModule,
    TranslatePipe,
    LocalDatePipe,
    GuestGroupModalComponent,
    GuestImportModalComponent,
    SendInviteModalComponent,
    MessageTemplateEditorComponent,
  ],
  templateUrl: './wedding-guests.html',
  styleUrl: './wedding-guests.css',
})
export class WeddingGuestsComponent {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly weddingContext = inject(WeddingContextService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly i18n = inject(I18nService);
  private readonly destroyRef = inject(DestroyRef);

  readonly filterPopoverContainer = viewChild<ElementRef<HTMLElement>>('filterPopoverContainer');
  readonly exportMenuContainer = viewChild<ElementRef<HTMLElement>>('exportMenuContainer');
  private workspaceSubscription?: Subscription;

  readonly AttendanceStatus = AttendanceStatus;
  readonly AgeGroup = AgeGroup;
  readonly ResponseSource = ResponseSource;

  readonly weddingId = computed(() => this.weddingContext.activeWeddingId() ?? '');
  readonly canManageGuests = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageGuests'),
  );
  readonly weddingContextInfo = computed<WeddingMessageContext>(() => {
    const w = this.weddingContext.activeWedding();
    return {
      name: w?.name ?? '',
      weddingDate: w?.weddingDate ?? '',
      location: w?.location ?? '',
    };
  });

  readonly isLoading = signal(true);
  readonly errorMessage = signal('');
  readonly summary = signal<GuestAttendanceSummary>({
    totalGroups: 0,
    sentGroups: 0,
    invitedCount: 0,
    confirmedCount: 0,
    pendingCount: 0,
    declinedCount: 0,
    confirmedAdults: 0,
    confirmedChildren: 0,
    confirmedInfants: 0,
    dietaryNotesCount: 0,
  });
  readonly groups = signal<GuestGroupResponse[]>([]);
  readonly customFields = signal<GuestCustomField[]>([]);
  readonly settings = signal<AttendanceSettings | null>(null);

  // View & modal state
  readonly showMessagesEditor = signal(false);
  readonly showGroupModal = signal(false);
  readonly showImportModal = signal(false);
  readonly showExportMenu = signal(false);
  readonly isExporting = signal(false);
  readonly editingGroup = signal<GuestGroupResponse | null>(null);
  readonly sendingGroup = signal<GuestGroupResponse | null>(null);
  readonly expandedGroupIds = signal<ReadonlySet<string>>(new Set());
  readonly rotatingConfirmGroupId = signal<string | null>(null);
  readonly toastState = signal<{ message: string; tone: 'default' | 'sage' | 'amber' } | null>(null);
  private toastTimer?: ReturnType<typeof setTimeout>;

  // Filters
  readonly searchQuery = signal('');
  readonly showFilterPopover = signal(false);
  readonly statusFilter = signal<StatusFilter>('all');
  readonly deliveryFilter = signal<DeliveryFilter>('all');
  readonly sideFilter = signal('all');
  readonly dietaryOnly = signal(false);

  readonly availableSides = computed(() => {
    const sides = new Set<string>();
    for (const g of this.groups()) {
      if (g.side?.trim()) sides.add(g.side.trim());
    }
    return Array.from(sides).sort((a, b) => a.localeCompare(b));
  });

  readonly activeFilterCount = computed(() => {
    let count = 0;
    if (this.statusFilter() !== 'all') count++;
    if (this.deliveryFilter() !== 'all') count++;
    if (this.sideFilter() !== 'all') count++;
    if (this.dietaryOnly()) count++;
    return count;
  });

  readonly filteredGroups = computed(() => {
    const q = this.searchQuery().trim().toLowerCase();
    const status = this.statusFilter();
    const delivery = this.deliveryFilter();
    const side = this.sideFilter();
    const dietary = this.dietaryOnly();

    return this.groups().filter((group) => {
      if (delivery === 'sent' && !group.inviteSentAt) return false;
      if (delivery === 'not_sent' && group.inviteSentAt) return false;
      if (side !== 'all' && (group.side?.trim() ?? '') !== side) return false;
      if (dietary && !group.guests.some((p) => !!p.dietaryNotes?.trim())) return false;

      if (status === 'confirmed' && !group.guests.some((p) => p.attendanceStatus === AttendanceStatus.Confirmed)) {
        return false;
      }
      if (status === 'pending' && !group.guests.some((p) => p.attendanceStatus === AttendanceStatus.Pending)) {
        return false;
      }
      if (status === 'declined' && !group.guests.every((p) => p.attendanceStatus === AttendanceStatus.Declined)) {
        return false;
      }

      if (q) {
        const haystacks = [
          group.name,
          group.contactName ?? '',
          group.phone ?? '',
          group.email ?? '',
          group.side ?? '',
          group.guestNote ?? '',
          ...group.guests.flatMap((p) => [p.fullName, p.dietaryNotes ?? '']),
          ...Object.values(group.customValues ?? {}),
        ];
        if (!haystacks.some((h) => h.toLowerCase().includes(q))) {
          return false;
        }
      }

      return true;
    });
  });

  readonly allExpanded = computed(() => {
    const list = this.filteredGroups();
    if (list.length === 0) return false;
    const expanded = this.expandedGroupIds();
    return list.every((g) => expanded.has(g.id));
  });

  constructor() {
    effect(() => {
      const id = this.weddingId();
      this.showMessagesEditor.set(false);
      this.showGroupModal.set(false);
      this.showImportModal.set(false);
      this.showExportMenu.set(false);
      this.showFilterPopover.set(false);
      this.editingGroup.set(null);
      this.sendingGroup.set(null);
      this.expandedGroupIds.set(new Set());
      this.rotatingConfirmGroupId.set(null);
      this.clearFilters();

      if (!id) {
        this.workspaceSubscription?.unsubscribe();
        this.groups.set([]);
        this.customFields.set([]);
        this.settings.set(null);
        this.isLoading.set(false);
        return;
      }

      this.loadWorkspace();
    });

    this.destroyRef.onDestroy(() => this.workspaceSubscription?.unsubscribe());
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    const target = event.target as Node | null;
    if (this.showFilterPopover()) {
      const filterEl = this.filterPopoverContainer()?.nativeElement;
      if (!filterEl || !target || !filterEl.contains(target)) {
        this.showFilterPopover.set(false);
      }
    }
    if (this.showExportMenu()) {
      const exportEl = this.exportMenuContainer()?.nativeElement;
      if (!exportEl || !target || !exportEl.contains(target)) {
        this.showExportMenu.set(false);
      }
    }
  }

  toggleFilterPopover(): void {
    const next = !this.showFilterPopover();
    this.showFilterPopover.set(next);
    if (next) {
      this.showExportMenu.set(false);
    }
  }

  toggleExportMenu(): void {
    const next = !this.showExportMenu();
    this.showExportMenu.set(next);
    if (next) {
      this.showFilterPopover.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.showFilterPopover.set(false);
    this.showExportMenu.set(false);
    this.showGroupModal.set(false);
    this.showImportModal.set(false);
    this.sendingGroup.set(null);
  }

  loadWorkspace(): void {
    const id = this.weddingId();
    if (!id) return;
    this.workspaceSubscription?.unsubscribe();
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.workspaceSubscription = this.guestService
      .getWorkspace(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (res) => {
          this.isLoading.set(false);
          this.summary.set(res.summary);
          this.groups.set(res.groups);
          this.customFields.set(res.customFields);
          this.settings.set(res.settings);
        },
        error: (err: unknown) => {
          this.isLoading.set(false);
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guests.loadError'),
          );
        },
      });
  }

  clearFilters(): void {
    this.statusFilter.set('all');
    this.deliveryFilter.set('all');
    this.sideFilter.set('all');
    this.dietaryOnly.set(false);
    this.searchQuery.set('');
  }

  toggleGroupExpand(groupId: string): void {
    this.expandedGroupIds.update((prev) => {
      const next = new Set(prev);
      if (next.has(groupId)) next.delete(groupId);
      else next.add(groupId);
      return next;
    });
  }

  toggleExpandAll(): void {
    if (this.allExpanded()) {
      this.expandedGroupIds.set(new Set());
    } else {
      this.expandedGroupIds.set(new Set(this.filteredGroups().map((g) => g.id)));
    }
  }

  openCreateGroup(): void {
    this.editingGroup.set(null);
    this.showGroupModal.set(true);
  }

  openImportModal(): void {
    this.showExportMenu.set(false);
    this.showImportModal.set(true);
  }

  onImportCompleted(result: CommitGuestImportResult): void {
    this.showImportModal.set(false);
    this.summary.set(result.summary);
    this.loadWorkspace();
    const message =
      result.skippedGroupsCount > 0
        ? this.i18n.t('guests.import.successWithSkippedToast', {
            groups: result.createdGroupsCount,
            guests: result.createdGuestsCount,
            skipped: result.skippedGroupsCount,
          })
        : this.i18n.t('guests.import.successToast', {
            groups: result.createdGroupsCount,
            guests: result.createdGuestsCount,
          });
    this.showToast(message, 'sage');
  }

  exportList(format: GuestExportFormat, filteredOnly: boolean): void {
    const id = this.weddingId();
    if (!id || this.isExporting()) return;
    this.showExportMenu.set(false);
    this.isExporting.set(true);

    const filters = filteredOnly
      ? {
          status: this.statusFilter(),
          delivery: this.deliveryFilter(),
          side: this.sideFilter(),
          dietaryOnly: this.dietaryOnly(),
        }
      : undefined;

    this.guestService.exportGuests(id, format, filters).subscribe({
      next: (blob) => {
        this.isExporting.set(false);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = `guests.${format}`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.showToast(this.i18n.t('guests.exportSuccess'), 'sage');
      },
      error: (err: unknown) => {
        this.isExporting.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.exportError'),
        );
      },
    });
  }

  openEditGroup(group: GuestGroupResponse): void {
    this.editingGroup.set(group);
    this.showGroupModal.set(true);
  }

  onGroupSaved(saved: GuestGroupResponse): void {
    const existed = this.groups().some((g) => g.id === saved.id);
    this.groups.update((list) =>
      existed ? list.map((g) => (g.id === saved.id ? saved : g)) : [...list, saved],
    );
    this.recomputeSummary();
    this.showGroupModal.set(false);
    this.editingGroup.set(null);
    this.showToast(this.i18n.t('guests.modal.savedToast', { name: saved.name }), 'sage');
  }

  onGroupDeleted(groupId: string): void {
    const removed = this.groups().find((g) => g.id === groupId);
    this.groups.update((list) => list.filter((g) => g.id !== groupId));
    this.recomputeSummary();
    this.showGroupModal.set(false);
    this.editingGroup.set(null);
    if (removed) {
      this.showToast(this.i18n.t('guests.modal.deletedToast', { name: removed.name }), 'amber');
    }
  }

  onGroupUpdatedSilently(updated: GuestGroupResponse): void {
    this.groups.update((list) => list.map((g) => (g.id === updated.id ? updated : g)));
    if (this.sendingGroup()?.id === updated.id) {
      this.sendingGroup.set(updated);
    }
    this.recomputeSummary();
  }

  onSettingsSaved(settings: AttendanceSettings): void {
    this.settings.set(settings);
  }

  onCustomFieldsChanged(fields: GuestCustomField[]): void {
    this.customFields.set(fields);
    // Refresh workspace so deleted keys scrubbed from groups reflect cleanly.
    this.loadWorkspace();
  }

  toggleInviteSent(group: GuestGroupResponse): void {
    const nextSent = !group.inviteSentAt;
    this.guestService.setInviteSent(this.weddingId(), group.id, { isSent: nextSent }).subscribe({
      next: (updated) => {
        this.onGroupUpdatedSilently(updated);
        this.showToast(
          this.i18n.t(nextSent ? 'guests.sentUpdated' : 'guests.notSentUpdated', {
            name: updated.name,
          }),
          'sage',
        );
      },
      error: (err: unknown) => {
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.loadError'),
        );
      },
    });
  }

  rotateLink(group: GuestGroupResponse): void {
    this.guestService.rotateConfirmCode(this.weddingId(), group.id).subscribe({
      next: (updated) => {
        this.rotatingConfirmGroupId.set(null);
        this.onGroupUpdatedSilently(updated);
        this.showToast(this.i18n.t('guests.replaceLinkSuccess', { name: updated.name }), 'amber');
      },
      error: (err: unknown) => {
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.loadError'),
        );
      },
    });
  }

  setGuestStatus(group: GuestGroupResponse, guest: GuestResponse, status: AttendanceStatus): void {
    if (!this.canManageGuests()) return;
    this.guestService
      .updateGuestStatus(this.weddingId(), group.id, guest.id, { status })
      .subscribe({
        next: (updated) => {
          this.onGroupUpdatedSilently(updated);
          const guestLabel = guest.fullName || this.i18n.t('guests.unnamedPlusOne');
          const statusLabel =
            status === AttendanceStatus.Confirmed
              ? this.i18n.t('guests.guestActionGoing')
              : status === AttendanceStatus.Declined
                ? this.i18n.t('guests.guestActionDeclined')
                : this.i18n.t('guests.guestActionPending');
          this.showToast(
            this.i18n.t('guests.statusUpdatedToast', { name: guestLabel, status: statusLabel }),
            'sage',
          );
        },
        error: (err: unknown) => {
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guests.loadError'),
          );
        },
      });
  }

  previewLinkUrl(group: GuestGroupResponse): string {
    return buildConfirmUrl(group.confirmCode);
  }

  getGroupStatusBadge(group: GuestGroupResponse): {
    label: string;
    cssClass: string;
  } {
    const total = group.guests.length;
    const confirmed = group.guests.filter((g) => g.attendanceStatus === AttendanceStatus.Confirmed).length;
    const declined = group.guests.filter((g) => g.attendanceStatus === AttendanceStatus.Declined).length;

    if (total > 0 && confirmed === total) {
      return { label: this.i18n.t('guests.statusAllGoing'), cssClass: 'guest-status-confirmed' };
    }
    if (total > 0 && declined === total) {
      return { label: this.i18n.t('guests.statusDeclined'), cssClass: 'guest-status-declined' };
    }
    if (confirmed > 0) {
      return {
        label: this.i18n.t('guests.statusPartialGoing', { confirmed, total }),
        cssClass: 'guest-status-confirmed',
      };
    }
    return { label: this.i18n.t('guests.statusPending'), cssClass: 'guest-status-pending' };
  }

  hasMissingDetail(group: GuestGroupResponse): boolean {
    const s = this.settings();
    if (!s) return false;
    return getMissingCustomFieldsForGroup(s.effectiveInviteTemplate, group, this.customFields()).length > 0;
  }

  getFilledCustomEntries(group: GuestGroupResponse): Array<{ label: string; value: string }> {
    const entries: Array<{ label: string; value: string }> = [];
    for (const f of this.customFields()) {
      const value = group.customValues?.[f.key]?.trim();
      if (value) {
        entries.push({ label: f.label, value });
      }
    }
    return entries;
  }

  getAgeLabel(ageGroup: AgeGroup): string {
    switch (ageGroup) {
      case AgeGroup.Child:
        return this.i18n.t('guests.ageChild');
      case AgeGroup.Infant:
        return this.i18n.t('guests.ageInfant');
      default:
        return this.i18n.t('guests.ageAdult');
    }
  }

  showToast(message: string, tone: 'default' | 'sage' | 'amber' = 'default'): void {
    this.toastState.set({ message, tone });
    if (this.toastTimer) clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => this.toastState.set(null), 3200);
  }

  private recomputeSummary(): void {
    const list = this.groups();
    const allGuests = list.flatMap((g) => g.guests);
    this.summary.set({
      totalGroups: list.length,
      sentGroups: list.filter((g) => !!g.inviteSentAt).length,
      invitedCount: allGuests.length,
      confirmedCount: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Confirmed).length,
      pendingCount: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Pending).length,
      declinedCount: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Declined).length,
      confirmedAdults: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Confirmed && g.ageGroup === AgeGroup.Adult).length,
      confirmedChildren: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Confirmed && g.ageGroup === AgeGroup.Child).length,
      confirmedInfants: allGuests.filter((g) => g.attendanceStatus === AttendanceStatus.Confirmed && g.ageGroup === AgeGroup.Infant).length,
      dietaryNotesCount: allGuests.filter((g) => !!g.dietaryNotes?.trim()).length,
    });
  }
}
