import {
  AfterViewInit,
  Component,
  ElementRef,
  EventEmitter,
  Input,
  OnChanges,
  OnInit,
  Output,
  SimpleChanges,
  ViewChild,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import type { AppLanguage } from '../../../../core/i18n/i18n.types';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  AttendanceSettings,
  BUILT_IN_MESSAGE_FIELDS,
  GuestCustomField,
  GuestGroupResponse,
  MessageSegment,
  MessageTemplateKind,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';
import {
  WeddingMessageContext,
  getDefaultTemplate,
  getLocalizedMessageLabels,
  parseTemplateToSegments,
  renderTemplatePreview,
  resolveMessageRenderLanguage,
  serializeSegmentsToTemplate,
} from '../../utils/guest-message.utils';

type EditorTab = 'invite' | 'reminder' | 'settings';

@Component({
  selector: 'app-message-template-editor',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './message-template-editor.html',
  styleUrl: './message-template-editor.css',
})
export class MessageTemplateEditorComponent implements OnInit, AfterViewInit, OnChanges {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly i18n = inject(I18nService);

  @Input({ required: true }) weddingId!: string;
  @Input({ required: true }) wedding!: WeddingMessageContext;
  @Input({ required: true }) settings!: AttendanceSettings;
  @Input() groups: GuestGroupResponse[] = [];
  @Input() customFields: GuestCustomField[] = [];
  @Input() canManage = true;

  @Output() back = new EventEmitter<void>();
  @Output() settingsSaved = new EventEmitter<AttendanceSettings>();
  @Output() customFieldsChanged = new EventEmitter<GuestCustomField[]>();
  @Output() groupUpdated = new EventEmitter<GuestGroupResponse>();
  @Output() toast = new EventEmitter<{ message: string; tone?: 'default' | 'sage' | 'amber' }>();

  @ViewChild('pillEditor') pillEditorRef?: ElementRef<HTMLDivElement>;
  @ViewChild('editorWrap') editorWrapRef?: ElementRef<HTMLDivElement>;
  @ViewChild('dropCaret') dropCaretRef?: ElementRef<HTMLDivElement>;

  readonly builtInFields = BUILT_IN_MESSAGE_FIELDS;

  readonly activeTab = signal<EditorTab>('invite');
  readonly inviteSegments = signal<MessageSegment[]>([]);
  readonly reminderSegments = signal<MessageSegment[]>([]);
  readonly previewGroupId = signal('');
  readonly showNewCustomForm = signal(false);
  readonly newCustomLabel = signal('');
  readonly newCustomDefault = signal('');
  readonly pendingDeleteFieldId = signal<string | null>(null);
  readonly isSaving = signal(false);
  readonly isCreatingField = signal(false);
  readonly errorMessage = signal('');
  readonly movingPillLabel = signal<string | null>(null);
  readonly quickFillDraft = signal<Partial<Record<string, string>>>({});

  // Settings form state
  confirmEnabled = true;
  confirmDeadline = '';
  confirmMessage = '';
  allowEditsBeforeDeadline = true;
  defaultPhoneCountryCode = '';

  private savedCaretRange: Range | null = null;
  private draggedPill: HTMLElement | null = null;
  private draggedNewToken: { key: string; isCustom: boolean } | null = null;
  private movingPill: HTMLElement | null = null;
  private lastDropRange: Range | null = null;
  private editorInitialized = false;

  readonly previewGroup = computed<GuestGroupResponse | null>(() => {
    const id = this.previewGroupId();
    return this.groups.find((g) => g.id === id) ?? this.groups[0] ?? null;
  });

  readonly activeTemplateKind = computed<MessageTemplateKind>(() =>
    this.activeTab() === 'reminder' ? 'reminder' : 'invite',
  );

  readonly renderedPreview = computed(() => {
    const isReminder = this.activeTemplateKind() === 'reminder';
    const segs = isReminder ? this.reminderSegments() : this.inviteSegments();
    const hasCustomTemplate = Boolean(
      (isReminder ? this.settings.reminderMessageTemplate : this.settings.inviteMessageTemplate)?.trim(),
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
      segs,
      this.previewGroup(),
      this.wedding,
      { confirmDeadline: this.confirmDeadline || null },
      this.customFields,
      lang,
      getLocalizedMessageLabels(lang, uiLang, uiLabels),
    );
  });

  ngOnInit(): void {
    this.hydrateFromInputs();
  }

  ngAfterViewInit(): void {
    this.editorInitialized = true;
    this.hydrateEditorDom();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['settings'] && !changes['settings'].firstChange) {
      this.hydrateFromInputs();
      this.hydrateEditorDom();
    }
    if (changes['groups'] && !this.previewGroupId() && this.groups.length > 0) {
      this.previewGroupId.set(this.groups[0].id);
    }
  }

  switchTab(tab: EditorTab): void {
    this.syncCurrentEditorIntoSignals();
    this.clearMovingMode();
    this.activeTab.set(tab);
    if (tab !== 'settings') {
      queueMicrotask(() => this.hydrateEditorDom());
    }
  }

  getBuiltInLabel(key: string): string {
    const meta = this.builtInFields.find((f) => f.key === key);
    return meta ? this.i18n.t(meta.labelKey) : key;
  }

  getTokenLabel(key: string, isCustom: boolean): string {
    if (isCustom) {
      const custom = this.customFields.find((f) => f.key === key);
      return custom?.label ?? key;
    }
    return this.getBuiltInLabel(key);
  }

  onChipDragStart(event: DragEvent, key: string, isCustom: boolean): void {
    this.clearMovingMode();
    this.draggedPill = null;
    this.draggedNewToken = { key, isCustom };
    if (event.dataTransfer) {
      event.dataTransfer.effectAllowed = 'copy';
      event.dataTransfer.setData('text/plain', key);
    }
  }

  onChipDragEnd(): void {
    this.draggedNewToken = null;
    this.hideDropCaret();
  }

  insertTokenFromToolbar(key: string, isCustom: boolean): void {
    if (!this.canManage) return;
    if (this.activeTab() === 'settings') {
      this.activeTab.set('invite');
      queueMicrotask(() => {
        this.hydrateEditorDom();
        this.insertPillAtCaret(key, isCustom);
      });
      return;
    }
    this.insertPillAtCaret(key, isCustom);
  }

  resetToDefault(): void {
    const lang = (this.settings.defaultLanguage || 'en') as AppLanguage;
    const kind = this.activeTemplateKind();
    const segments = parseTemplateToSegments(getDefaultTemplate(kind, lang));
    if (kind === 'reminder') {
      this.reminderSegments.set(segments);
    } else {
      this.inviteSegments.set(segments);
    }
    this.hydrateEditorDom();
    this.toast.emit({
      message: this.i18n.t('guestsEditor.resetToast', { lang }),
      tone: 'amber',
    });
  }

  createCustomField(): void {
    const label = this.newCustomLabel().trim();
    if (!label || this.isCreatingField()) return;

    this.isCreatingField.set(true);
    this.errorMessage.set('');
    this.guestService
      .createCustomField(this.weddingId, {
        label,
        defaultValue: this.newCustomDefault().trim() || null,
      })
      .subscribe({
        next: (created) => {
          this.isCreatingField.set(false);
          const next = [...this.customFields, created];
          this.customFields = next;
          this.customFieldsChanged.emit(next);
          this.newCustomLabel.set('');
          this.newCustomDefault.set('');
          this.showNewCustomForm.set(false);
          this.toast.emit({
            message: this.i18n.t('guestsEditor.newCustomCreated', { label: created.label }),
            tone: 'sage',
          });
          this.insertTokenFromToolbar(created.key, true);
        },
        error: (err: unknown) => {
          this.isCreatingField.set(false);
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guestsEditor.saveError'),
          );
        },
      });
  }

  deleteCustomField(field: GuestCustomField): void {
    this.guestService.deleteCustomField(this.weddingId, field.id).subscribe({
      next: () => {
        this.pendingDeleteFieldId.set(null);
        const next = this.customFields.filter((f) => f.id !== field.id);
        this.customFields = next;
        this.customFieldsChanged.emit(next);
        // Strip removed pill from local editor signals immediately.
        this.inviteSegments.update((segs) =>
          segs.filter((s) => !(s.type === 'token' && s.isCustom && s.key === field.key)),
        );
        this.reminderSegments.update((segs) =>
          segs.filter((s) => !(s.type === 'token' && s.isCustom && s.key === field.key)),
        );
        this.hydrateEditorDom();
      },
      error: (err: unknown) => {
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guestsEditor.saveError'),
        );
      },
    });
  }

  saveAll(): void {
    if (!this.canManage || this.isSaving()) return;
    this.syncCurrentEditorIntoSignals();

    const inviteSerialized = serializeSegmentsToTemplate(this.inviteSegments()).trim();
    const reminderSerialized = serializeSegmentsToTemplate(this.reminderSegments()).trim();

    this.isSaving.set(true);
    this.errorMessage.set('');
    this.guestService
      .updateSettings(this.weddingId, {
        confirmEnabled: this.confirmEnabled,
        confirmDeadline: this.confirmDeadline || null,
        confirmMessage: this.confirmMessage.trim() || null,
        allowEditsBeforeDeadline: this.allowEditsBeforeDeadline,
        defaultPhoneCountryCode: this.defaultPhoneCountryCode.trim() || null,
        inviteMessageTemplate: inviteSerialized || null,
        reminderMessageTemplate: reminderSerialized || null,
      })
      .subscribe({
        next: (saved) => {
          this.isSaving.set(false);
          this.settingsSaved.emit(saved);
          this.toast.emit({
            message: this.i18n.t('guestsEditor.savedToast'),
            tone: 'sage',
          });
        },
        error: (err: unknown) => {
          this.isSaving.set(false);
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guestsEditor.saveError'),
          );
        },
      });
  }

  updateQuickFill(key: string, value: string): void {
    this.quickFillDraft.update((prev) => ({ ...prev, [key]: value }));
  }

  saveQuickFillForPreviewGroup(): void {
    const grp = this.previewGroup();
    if (!grp) return;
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
          this.quickFillDraft.set({});
          this.groups = this.groups.map((g) => (g.id === updated.id ? updated : g));
          this.groupUpdated.emit(updated);
          this.toast.emit({
            message: this.i18n.t('guests.send.detailsSaved', { name: updated.name }),
            tone: 'sage',
          });
        },
        error: (err: unknown) => {
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guests.modal.saveError'),
          );
        },
      });
  }

  // --- Contenteditable Pill Editor Handlers ---

  onEditorInput(): void {
    this.syncCurrentEditorIntoSignals();
  }

  onEditorSelectionEvent(): void {
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor) return;
    const sel = window.getSelection();
    if (!sel || sel.rangeCount === 0) return;
    const range = sel.getRangeAt(0);
    if (editor.contains(range.commonAncestorContainer)) {
      this.savedCaretRange = range.cloneRange();
    }
  }

  onEditorKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape' && this.movingPill) {
      event.preventDefault();
      this.clearMovingMode();
      return;
    }

    if (event.key === 'Backspace') {
      const editor = this.pillEditorRef?.nativeElement;
      const sel = window.getSelection();
      if (!editor || !sel || sel.rangeCount === 0 || !sel.isCollapsed) return;
      const range = sel.getRangeAt(0);
      if (range.startContainer === editor && range.startOffset > 0) {
        const prev = editor.childNodes[range.startOffset - 1] as HTMLElement | undefined;
        if (prev?.dataset?.['token']) {
          event.preventDefault();
          this.cleanupOldPillSpacing(prev);
          prev.remove();
          editor.normalize();
          this.syncCurrentEditorIntoSignals();
        }
      }
    }
  }

  onEditorPaste(event: ClipboardEvent): void {
    event.preventDefault();
    const text = event.clipboardData?.getData('text/plain') ?? '';
    if (!text) return;
    const sel = window.getSelection();
    if (!sel || sel.rangeCount === 0) return;
    const range = sel.getRangeAt(0);
    range.deleteContents();
    const textNode = document.createTextNode(text);
    range.insertNode(textNode);
    range.setStartAfter(textNode);
    range.collapse(true);
    sel.removeAllRanges();
    sel.addRange(range);
    this.savedCaretRange = range.cloneRange();
    this.syncCurrentEditorIntoSignals();
  }

  onEditorClick(event: MouseEvent): void {
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor) return;
    const target = event.target as HTMLElement | null;

    const removeBtn = target?.closest?.('[data-remove-pill]') as HTMLElement | null;
    if (removeBtn) {
      event.preventDefault();
      const pill = removeBtn.closest('[data-token]') as HTMLElement | null;
      if (pill) {
        if (this.movingPill === pill) this.clearMovingMode();
        this.cleanupOldPillSpacing(pill);
        pill.remove();
        editor.normalize();
        this.syncCurrentEditorIntoSignals();
      }
      return;
    }

    const clickedPill = target?.closest?.('[data-token]') as HTMLElement | null;
    if (this.movingPill) {
      event.preventDefault();
      if (clickedPill === this.movingPill) {
        this.clearMovingMode();
        return;
      }
      const range = this.getCaretRangeFromPoint(editor, event.clientX, event.clientY);
      if (range) {
        this.placePillAtRange(editor, this.movingPill, range, true);
      }
      this.clearMovingMode();
      return;
    }

    if (clickedPill && this.canManage) {
      event.preventDefault();
      this.startMovingPill(clickedPill);
    }
  }

  onEditorDragStart(event: DragEvent): void {
    const target = event.target as HTMLElement | null;
    const pill = target?.closest?.('[data-token]') as HTMLElement | null;
    if (!pill || target?.closest?.('[data-remove-pill]')) {
      event.preventDefault();
      return;
    }
    this.clearMovingMode();
    this.draggedPill = pill;
    this.draggedNewToken = null;
    pill.classList.add('wp-pill-dragging');
    if (event.dataTransfer) {
      event.dataTransfer.effectAllowed = 'move';
      event.dataTransfer.setData('text/plain', pill.dataset['token'] ?? '');
    }
  }

  onEditorDragEnd(): void {
    if (this.draggedPill) {
      this.draggedPill.classList.remove('wp-pill-dragging');
    }
    this.draggedPill = null;
    this.draggedNewToken = null;
    this.hideDropCaret();
  }

  onEditorDragOver(event: DragEvent): void {
    if (!this.draggedPill && !this.draggedNewToken) return;
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor) return;
    event.preventDefault();
    const range = this.getCaretRangeFromPoint(editor, event.clientX, event.clientY);
    if (range) {
      this.lastDropRange = range;
      this.positionDropCaret(range);
    }
  }

  onEditorDragLeave(event: DragEvent): void {
    const editor = this.pillEditorRef?.nativeElement;
    const related = event.relatedTarget as Node | null;
    if (editor && (!related || !editor.contains(related))) {
      this.hideDropCaret();
    }
  }

  onEditorDrop(event: DragEvent): void {
    if (!this.draggedPill && !this.draggedNewToken) return;
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor) return;
    event.preventDefault();
    const range =
      this.lastDropRange ?? this.getCaretRangeFromPoint(editor, event.clientX, event.clientY);
    this.hideDropCaret();

    if (!range) return;

    if (this.draggedPill) {
      const pill = this.draggedPill;
      pill.classList.remove('wp-pill-dragging');
      this.draggedPill = null;
      this.placePillAtRange(editor, pill, range, true);
    } else if (this.draggedNewToken) {
      const token = this.draggedNewToken;
      this.draggedNewToken = null;
      const pill = this.createPillElement(token.key, token.isCustom);
      this.placePillAtRange(editor, pill, range, false);
    }
  }

  clearMovingMode(): void {
    if (this.movingPill) {
      this.movingPill.classList.remove('wp-pill-moving');
      this.movingPill = null;
    }
    this.movingPillLabel.set(null);
  }

  private startMovingPill(pillEl: HTMLElement): void {
    this.clearMovingMode();
    this.movingPill = pillEl;
    pillEl.classList.add('wp-pill-moving');
    const key = pillEl.dataset['token'] ?? '';
    const isCustom = pillEl.dataset['custom'] === 'true';
    this.movingPillLabel.set(this.getTokenLabel(key, isCustom));
  }

  private hydrateFromInputs(): void {
    this.inviteSegments.set(parseTemplateToSegments(this.settings.effectiveInviteTemplate));
    this.reminderSegments.set(parseTemplateToSegments(this.settings.effectiveReminderTemplate));
    this.confirmEnabled = this.settings.confirmEnabled;
    this.confirmDeadline = this.settings.confirmDeadline ?? '';
    this.confirmMessage = this.settings.confirmMessage ?? '';
    this.allowEditsBeforeDeadline = this.settings.allowEditsBeforeDeadline;
    this.defaultPhoneCountryCode = this.settings.defaultPhoneCountryCode ?? '';
    if (!this.previewGroupId() && this.groups.length > 0) {
      this.previewGroupId.set(this.groups[0].id);
    }
  }

  private hydrateEditorDom(): void {
    if (!this.editorInitialized) return;
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor || this.activeTab() === 'settings') return;

    const segments =
      this.activeTemplateKind() === 'reminder'
        ? this.reminderSegments()
        : this.inviteSegments();

    editor.innerHTML = '';
    for (const seg of segments) {
      if (seg.type === 'text') {
        const lines = seg.value.split('\n');
        lines.forEach((line, idx) => {
          if (idx > 0) editor.appendChild(document.createElement('br'));
          if (line.length > 0) editor.appendChild(document.createTextNode(line));
        });
      } else {
        editor.appendChild(this.createPillElement(seg.key, seg.isCustom));
      }
    }
    this.savedCaretRange = null;
  }

  private createPillElement(key: string, isCustom: boolean): HTMLSpanElement {
    const known = !isCustom || this.customFields.some((f) => f.key === key);
    const pill = document.createElement('span');
    pill.setAttribute('contenteditable', 'false');
    pill.setAttribute('draggable', this.canManage ? 'true' : 'false');
    pill.dataset['token'] = key;
    pill.dataset['custom'] = isCustom ? 'true' : 'false';
    pill.className = `wp-pill ${!known ? 'wp-pill-unknown' : isCustom ? 'wp-pill-custom' : 'wp-pill-builtin'}`;

    const grip = document.createElement('span');
    grip.className = 'wp-pill-grip';
    grip.setAttribute('aria-hidden', 'true');
    grip.textContent = '⋮⋮';
    pill.appendChild(grip);

    const text = document.createElement('span');
    text.textContent = this.getTokenLabel(key, isCustom);
    pill.appendChild(text);

    if (this.canManage) {
      const removeBtn = document.createElement('button');
      removeBtn.type = 'button';
      removeBtn.className = 'wp-pill-x';
      removeBtn.dataset['removePill'] = 'true';
      removeBtn.setAttribute('aria-label', this.i18n.t('common.remove'));
      removeBtn.textContent = '×';
      pill.appendChild(removeBtn);
    }

    return pill;
  }

  private syncCurrentEditorIntoSignals(): void {
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor || this.activeTab() === 'settings') return;

    const segments = this.serializeEditorDom(editor);
    if (this.activeTemplateKind() === 'reminder') {
      this.reminderSegments.set(segments);
    } else {
      this.inviteSegments.set(segments);
    }
  }

  private serializeEditorDom(root: Node): MessageSegment[] {
    const segments: MessageSegment[] = [];
    const pushText = (value: string): void => {
      if (!value) return;
      const last = segments[segments.length - 1];
      if (last && last.type === 'text') {
        last.value += value;
      } else {
        segments.push({ type: 'text', value });
      }
    };

    const walk = (node: Node): void => {
      if (node.nodeType === Node.TEXT_NODE) {
        pushText((node.nodeValue ?? '').replace(/\u200b/g, ''));
        return;
      }
      if (node.nodeType !== Node.ELEMENT_NODE) return;

      const el = node as HTMLElement;
      const tokenKey = el.dataset['token'];
      if (tokenKey) {
        segments.push({
          type: 'token',
          key: tokenKey,
          isCustom: el.dataset['custom'] === 'true',
        });
        return;
      }

      if (el.tagName === 'BR') {
        pushText('\n');
        return;
      }

      const isBlock = el !== root && (el.tagName === 'DIV' || el.tagName === 'P');
      if (isBlock && segments.length > 0) {
        const last = segments[segments.length - 1];
        if (!(last.type === 'text' && last.value.endsWith('\n'))) {
          pushText('\n');
        }
      }

      el.childNodes.forEach((child) => walk(child));
    };

    root.childNodes.forEach((child) => walk(child));
    return segments;
  }

  private insertPillAtCaret(key: string, isCustom: boolean): void {
    const editor = this.pillEditorRef?.nativeElement;
    if (!editor) return;

    const pill = this.createPillElement(key, isCustom);
    editor.focus();

    let range: Range;
    const sel = window.getSelection();
    if (this.savedCaretRange && editor.contains(this.savedCaretRange.commonAncestorContainer)) {
      range = this.savedCaretRange.cloneRange();
    } else if (sel && sel.rangeCount > 0 && editor.contains(sel.getRangeAt(0).commonAncestorContainer)) {
      range = sel.getRangeAt(0).cloneRange();
    } else {
      range = document.createRange();
      range.selectNodeContents(editor);
      range.collapse(false);
    }

    range.deleteContents();
    this.placePillAtRange(editor, pill, range, false);
  }

  private placePillAtRange(
    editor: HTMLElement,
    pillNode: HTMLElement,
    range: Range,
    isExistingMove: boolean,
  ): void {
    if (!editor.contains(range.startContainer)) return;
    if (isExistingMove && this.isRangeDirectlyAdjacentTo(range, pillNode)) return;

    const bookmark = document.createComment('pill-drop-marker');
    const target = range.cloneRange();
    target.collapse(true);
    target.insertNode(bookmark);

    if (isExistingMove && pillNode.parentNode) {
      this.cleanupOldPillSpacing(pillNode);
      const parent = pillNode.parentNode;
      pillNode.remove();
      parent.normalize();
    }

    const insertRange = document.createRange();
    insertRange.setStartBefore(bookmark);
    insertRange.collapse(true);

    const prevChar = this.getAdjacentChar(insertRange, 'before');
    const nextChar = this.getAdjacentChar(insertRange, 'after');
    const needBefore = prevChar !== '' && !/[\s(["'¿¡]/.test(prevChar);
    const needAfter = nextChar !== '' && !/[\s,.;:!?)"']/.test(nextChar);

    if (needBefore) {
      bookmark.parentNode?.insertBefore(document.createTextNode(' '), bookmark);
    }
    bookmark.parentNode?.insertBefore(pillNode, bookmark);
    const afterText = needAfter ? document.createTextNode(' ') : null;
    if (afterText) {
      bookmark.parentNode?.insertBefore(afterText, bookmark);
    }
    const parent = bookmark.parentNode;
    bookmark.remove();
    parent?.normalize();

    const sel = window.getSelection();
    if (sel) {
      const finalRange = document.createRange();
      if (afterText?.parentNode) {
        finalRange.setStartAfter(afterText);
      } else if (pillNode.parentNode) {
        finalRange.setStartAfter(pillNode);
      }
      finalRange.collapse(true);
      sel.removeAllRanges();
      sel.addRange(finalRange);
      this.savedCaretRange = finalRange.cloneRange();
    }

    this.syncCurrentEditorIntoSignals();
  }

  private getCaretRangeFromPoint(editor: HTMLElement, clientX: number, clientY: number): Range | null {
    const doc = document as Document & {
      caretPositionFromPoint?: (x: number, y: number) => { offsetNode: Node; offset: number } | null;
      caretRangeFromPoint?: (x: number, y: number) => Range | null;
    };

    let node: Node | null = null;
    let offset = 0;

    if (doc.caretPositionFromPoint) {
      const pos = doc.caretPositionFromPoint(clientX, clientY);
      if (!pos) return null;
      node = pos.offsetNode;
      offset = pos.offset;
    } else if (doc.caretRangeFromPoint) {
      const hit = doc.caretRangeFromPoint(clientX, clientY);
      if (!hit) return null;
      node = hit.startContainer;
      offset = hit.startOffset;
    } else {
      return null;
    }

    if (!editor.contains(node)) return null;

    const el = node.nodeType === Node.ELEMENT_NODE ? (node as HTMLElement) : node.parentElement;
    const hitPill = el?.closest?.('[data-token]') as HTMLElement | null;
    const range = document.createRange();

    if (hitPill && editor.contains(hitPill)) {
      const rect = hitPill.getBoundingClientRect();
      if (clientX < rect.left + rect.width / 2) {
        range.setStartBefore(hitPill);
      } else {
        range.setStartAfter(hitPill);
      }
      range.collapse(true);
      return range;
    }

    try {
      range.setStart(node, offset);
      range.collapse(true);
      return range;
    } catch {
      return null;
    }
  }

  private positionDropCaret(range: Range): void {
    const wrapEl = this.editorWrapRef?.nativeElement;
    const caretEl = this.dropCaretRef?.nativeElement;
    if (!wrapEl || !caretEl) return;

    const wrapRect = wrapEl.getBoundingClientRect();
    let rect = range.getBoundingClientRect();
    if (rect.width === 0 && rect.height === 0 && range.getClientRects().length > 0) {
      rect = range.getClientRects()[0];
    }

    const height = Math.max(rect.height || 20, 18);
    caretEl.style.left = `${Math.max(4, rect.left - wrapRect.left - 1)}px`;
    caretEl.style.top = `${Math.max(4, rect.top - wrapRect.top)}px`;
    caretEl.style.height = `${height}px`;
    caretEl.style.display = 'block';
  }

  private hideDropCaret(): void {
    const caretEl = this.dropCaretRef?.nativeElement;
    if (caretEl) caretEl.style.display = 'none';
    this.lastDropRange = null;
  }

  private isRangeDirectlyAdjacentTo(range: Range, pillNode: Node): boolean {
    const parent = pillNode.parentNode;
    if (range.startContainer === parent && parent) {
      const idx = Array.from(parent.childNodes).indexOf(pillNode as ChildNode);
      if (idx >= 0 && (range.startOffset === idx || range.startOffset === idx + 1)) return true;
    }
    return pillNode.contains(range.startContainer);
  }

  private cleanupOldPillSpacing(pillNode: Node): void {
    const prev = pillNode.previousSibling;
    const next = pillNode.nextSibling;
    if (prev?.nodeType === Node.TEXT_NODE && next?.nodeType === Node.TEXT_NODE) {
      const pVal = prev.nodeValue ?? '';
      const nVal = next.nodeValue ?? '';
      if (/[ \t]$/.test(pVal) && /^[ \t]/.test(nVal)) {
        next.nodeValue = nVal.replace(/^[ \t]+/, '');
      }
      if (/[ \t]$/.test(pVal) && /^[,.;:!?)]/.test(next.nodeValue ?? '')) {
        prev.nodeValue = pVal.replace(/[ \t]+$/, '');
      }
    }
  }

  private getAdjacentChar(range: Range, direction: 'before' | 'after'): string {
    const node = range.startContainer;
    const offset = range.startOffset;
    if (node.nodeType === Node.TEXT_NODE) {
      const val = node.nodeValue ?? '';
      if (direction === 'before' && offset > 0) return val[offset - 1];
      if (direction === 'after' && offset < val.length) return val[offset];
    }

    const probe =
      node.nodeType === Node.ELEMENT_NODE
        ? direction === 'before'
          ? node.childNodes[offset - 1]
          : node.childNodes[offset]
        : direction === 'before'
          ? node.previousSibling
          : node.nextSibling;

    if (!probe) return '';
    if (probe.nodeType === Node.TEXT_NODE) {
      const val = probe.nodeValue ?? '';
      return val ? (direction === 'before' ? val[val.length - 1] : val[0]) : '';
    }
    if (probe.nodeType === Node.ELEMENT_NODE) {
      const el = probe as HTMLElement;
      if (el.tagName === 'BR') return '\n';
      if (el.dataset['token']) return 'X';
    }
    return '';
  }
}
