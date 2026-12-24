import { Component, EventEmitter, Input, OnInit, Output, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  AttendanceSettings,
  GuestCustomField,
  GuestGroupResponse,
  MessageTemplateKind,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';
import {
  WeddingMessageContext,
  buildConfirmUrl,
  buildWhatsAppUrl,
  getLocalizedMessageLabels,
  parseTemplateToSegments,
  renderTemplatePreview,
  resolveMessageRenderLanguage,
} from '../../utils/guest-message.utils';

@Component({
  selector: 'app-send-invite-modal',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './send-invite-modal.html',
  styleUrl: './send-invite-modal.css',
})
export class SendInviteModalComponent implements OnInit {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly i18n = inject(I18nService);

  @Input({ required: true }) weddingId!: string;
  @Input({ required: true }) wedding!: WeddingMessageContext;
  @Input({ required: true }) group!: GuestGroupResponse;
  @Input({ required: true }) settings!: AttendanceSettings;
  @Input() customFields: GuestCustomField[] = [];

  @Output() closed = new EventEmitter<void>();
  @Output() groupUpdated = new EventEmitter<GuestGroupResponse>();
  @Output() toast = new EventEmitter<string>();

  readonly templateKind = signal<MessageTemplateKind>('invite');
  readonly quickFillDraft = signal<Partial<Record<string, string>>>({});
  readonly isSavingDetails = signal(false);
  readonly errorMessage = signal('');

  private readonly currentGroupSignal = signal<GuestGroupResponse | null>(null);

  readonly activeGroup = computed(() => this.currentGroupSignal() ?? this.group);

  readonly canNativeShare =
    typeof navigator !== 'undefined' && typeof navigator.share === 'function';

  readonly rendered = computed(() => {
    const grp = this.activeGroup();
    const isInvite = this.templateKind() === 'invite';
    const raw = isInvite
      ? this.settings.effectiveInviteTemplate
      : this.settings.effectiveReminderTemplate;
    const hasCustomTemplate = Boolean(
      (isInvite ? this.settings.inviteMessageTemplate : this.settings.reminderMessageTemplate)?.trim(),
    );
    const uiLang = this.i18n.language();
    const lang = resolveMessageRenderLanguage(
      this.settings.defaultLanguage,
      uiLang,
      hasCustomTemplate,
    );
    const uiLabels = {
      andWord: this.i18n.t('confirm.conjoinerAnd'),
      plusOneFallback: this.i18n.t('confirm.plusOneGuest'),
      deadlineFallback: this.i18n.t('guestsEditor.sampleDeadlineFallback'),
      missingLabel: (label: string) =>
        this.i18n.t('guestsEditor.missingPreviewPlaceholder', { label }),
    };
    return renderTemplatePreview(
      parseTemplateToSegments(raw),
      grp,
      this.wedding,
      this.settings,
      this.customFields,
      lang,
      getLocalizedMessageLabels(lang, uiLang, uiLabels),
    );
  });

  readonly confirmUrl = computed(() => buildConfirmUrl(this.activeGroup().confirmCode));

  ngOnInit(): void {
    this.currentGroupSignal.set(this.group);
    this.templateKind.set(this.group.inviteSentAt ? 'reminder' : 'invite');
  }

  updateQuickFill(key: string, value: string): void {
    this.quickFillDraft.update((prev) => ({ ...prev, [key]: value }));
  }

  saveQuickFillDetails(): void {
    const grp = this.activeGroup();
    const draft = this.quickFillDraft();
    const merged: Record<string, string> = { ...(grp.customValues ?? {}) };
    let changed = false;

    for (const [k, v] of Object.entries(draft)) {
      const trimmed = (v ?? '').trim();
      if (trimmed) {
        merged[k] = trimmed;
        changed = true;
      }
    }

    if (!changed) return;

    this.isSavingDetails.set(true);
    this.errorMessage.set('');
    this.guestService
      .updateGroup(this.weddingId, grp.id, {
        name: grp.name,
        contactName: grp.contactName ?? null,
        phone: grp.phone ?? null,
        email: grp.email ?? null,
        side: grp.side ?? null,
        customValues: merged,
        guests: grp.guests.map((g) => ({
          id: g.id,
          fullName: g.fullName,
          ageGroup: g.ageGroup,
          isPlusOne: g.isPlusOne,
          dietaryNotes: g.dietaryNotes ?? null,
        })),
      })
      .subscribe({
        next: (updated) => {
          this.isSavingDetails.set(false);
          this.currentGroupSignal.set(updated);
          this.quickFillDraft.set({});
          this.groupUpdated.emit(updated);
          this.toast.emit(this.i18n.t('guests.send.detailsSaved', { name: updated.name }));
        },
        error: (err: unknown) => {
          this.isSavingDetails.set(false);
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guests.modal.saveError'),
          );
        },
      });
  }

  openWhatsAppAndMarkSent(): void {
    const grp = this.activeGroup();
    const waUrl = buildWhatsAppUrl(
      grp.phone,
      this.rendered().plain,
      this.settings.effectivePhoneCountryCode,
    );

    if (typeof window !== 'undefined') {
      window.open(waUrl, '_blank', 'noopener,noreferrer');
    }

    this.guestService.setInviteSent(this.weddingId, grp.id, { isSent: true }).subscribe({
      next: (updated) => {
        this.currentGroupSignal.set(updated);
        this.groupUpdated.emit(updated);
        this.toast.emit(this.i18n.t('guests.sentUpdated', { name: updated.name }));
      },
      error: () => {
        // Non-blocking: WhatsApp already opened.
      },
    });
  }

  copyMessage(): void {
    void this.writeClipboard(this.rendered().plain, 'guests.send.copiedMessage');
  }

  copyLink(): void {
    void this.writeClipboard(this.confirmUrl(), 'guests.send.copiedLink');
  }

  shareNative(): void {
    if (!this.canNativeShare) return;
    void navigator
      .share({
        title: this.i18n.t('guests.send.previewTitle', { wedding: this.wedding.name }),
        text: this.rendered().plain,
      })
      .catch(() => {});
  }

  private async writeClipboard(text: string, toastKey: 'guests.send.copiedMessage' | 'guests.send.copiedLink'): Promise<void> {
    try {
      await navigator.clipboard.writeText(text);
      this.toast.emit(this.i18n.t(toastKey));
    } catch {
      // Clipboard may be unavailable in restricted contexts.
    }
  }
}
