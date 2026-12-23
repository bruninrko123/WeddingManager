import {
  Component,
  EventEmitter,
  Input,
  Output,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import type { TranslationKey } from '../../../../core/i18n/i18n.types';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  AgeGroup,
  CommitGuestImportResult,
  DuplicatePolicy,
  GuestCustomField,
  GuestExportFormat,
  GuestGroupResponse,
  ParsedSpreadsheetResponse,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';
import {
  ImportGroupDraft,
  ImportGuestDraft,
  buildDraftsFromSpreadsheetRows,
  flagDuplicateDrafts,
  parseQuickPaste,
  toCommitGroupsPayload,
} from '../../utils/quick-paste.utils';

interface MappingFieldMeta {
  key: string;
  label: string;
}

const CANONICAL_FIELDS: ReadonlyArray<{ key: string; labelKey: TranslationKey }> = [
  { key: 'group', labelKey: 'guests.import.field.group' },
  { key: 'guest_name', labelKey: 'guests.import.field.guest_name' },
  { key: 'contact_name', labelKey: 'guests.import.field.contact_name' },
  { key: 'phone', labelKey: 'guests.import.field.phone' },
  { key: 'email', labelKey: 'guests.import.field.email' },
  { key: 'side', labelKey: 'guests.import.field.side' },
  { key: 'age_group', labelKey: 'guests.import.field.age_group' },
  { key: 'dietary_notes', labelKey: 'guests.import.field.dietary_notes' },
  { key: 'is_plus_one', labelKey: 'guests.import.field.is_plus_one' },
];

@Component({
  selector: 'app-guest-import-modal',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './guest-import-modal.html',
  styleUrl: './guest-import-modal.css',
})
export class GuestImportModalComponent {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly i18n = inject(I18nService);

  @Input({ required: true }) weddingId = '';
  @Input() existingGroups: GuestGroupResponse[] = [];
  @Input() customFields: GuestCustomField[] = [];

  @Output() closed = new EventEmitter<void>();
  @Output() imported = new EventEmitter<CommitGuestImportResult>();

  readonly AgeGroup = AgeGroup;

  readonly step = signal<'source' | 'preview'>('source');
  readonly sourceTab = signal<'upload' | 'paste'>('upload');
  readonly isDragOver = signal(false);
  readonly isParsing = signal(false);
  readonly isCommitting = signal(false);
  readonly isDownloadingTemplate = signal(false);
  readonly errorMessage = signal('');

  readonly selectedFileName = signal('');
  readonly pasteText = signal('');
  readonly parsedSheet = signal<ParsedSpreadsheetResponse | null>(null);
  readonly columnMapping = signal<Record<string, string | null>>({});
  readonly drafts = signal<ImportGroupDraft[]>([]);
  readonly duplicatePolicy = signal<DuplicatePolicy>('skip');

  readonly mappingFields = computed<MappingFieldMeta[]>(() => {
    const base = CANONICAL_FIELDS.map((f) => ({
      key: f.key,
      label: this.i18n.t(f.labelKey),
    }));
    const custom = this.customFields.map((f) => ({
      key: `custom:${f.key}`,
      label: f.label,
    }));
    return [...base, ...custom];
  });

  readonly duplicateCount = computed(() => this.drafts().filter((d) => d.isDuplicate).length);
  readonly totalGuestCount = computed(() =>
    this.drafts().reduce((sum, group) => sum + group.guests.length, 0),
  );
  readonly importableGroupCount = computed(() => {
    const list = this.drafts();
    return this.duplicatePolicy() === 'skip'
      ? list.filter((d) => !d.isDuplicate).length
      : list.length;
  });

  setSourceTab(tab: 'upload' | 'paste'): void {
    this.sourceTab.set(tab);
    this.errorMessage.set('');
  }

  onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.isDragOver.set(true);
  }

  onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.isDragOver.set(false);
  }

  onDrop(event: DragEvent): void {
    event.preventDefault();
    this.isDragOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) {
      this.handleFileSelected(file);
    }
  }

  onFileInputChange(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      this.handleFileSelected(file);
    }
    input.value = '';
  }

  handleFileSelected(file: File): void {
    if (!this.weddingId) return;
    this.errorMessage.set('');
    this.isParsing.set(true);
    this.selectedFileName.set(file.name);

    this.guestService.parseImportFile(this.weddingId, file).subscribe({
      next: (parsed) => {
        this.isParsing.set(false);
        this.parsedSheet.set(parsed);
        const mapping: Record<string, string | null> = { ...parsed.suggestedMapping };
        this.columnMapping.set(mapping);
        this.rebuildDraftsFromSheet(parsed, mapping);
        this.step.set('preview');
      },
      error: (err: unknown) => {
        this.isParsing.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.import.parseError'),
        );
      },
    });
  }

  downloadTemplate(format: GuestExportFormat): void {
    if (!this.weddingId || this.isDownloadingTemplate()) return;
    this.isDownloadingTemplate.set(true);
    this.errorMessage.set('');

    this.guestService.downloadTemplate(this.weddingId, format).subscribe({
      next: (blob) => {
        this.isDownloadingTemplate.set(false);
        this.triggerBrowserDownload(blob, `guests-template.${format}`);
      },
      error: (err: unknown) => {
        this.isDownloadingTemplate.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.import.templateError'),
        );
      },
    });
  }

  previewQuickPaste(): void {
    this.errorMessage.set('');
    const parsedDrafts = parseQuickPaste(this.pasteText(), this.customFields);
    if (parsedDrafts.length === 0) {
      this.errorMessage.set(this.i18n.t('guests.import.noPasteMatches'));
      return;
    }

    this.parsedSheet.set(null);
    this.drafts.set(flagDuplicateDrafts(parsedDrafts, this.existingGroups));
    this.step.set('preview');
  }

  onMappingChange(fieldKey: string, headerValue: string): void {
    const nextMapping: Record<string, string | null> = {
      ...this.columnMapping(),
      [fieldKey]: headerValue || null,
    };
    this.columnMapping.set(nextMapping);
    const sheet = this.parsedSheet();
    if (sheet) {
      this.rebuildDraftsFromSheet(sheet, nextMapping);
    }
  }

  backToSource(): void {
    this.errorMessage.set('');
    this.step.set('source');
  }

  removeGroup(localId: string): void {
    this.drafts.update((list) => list.filter((g) => g.localId !== localId));
  }

  removeGuest(groupLocalId: string, guestLocalId: string): void {
    this.drafts.update((list) =>
      list
        .map((group) => {
          if (group.localId !== groupLocalId) return group;
          return {
            ...group,
            guests: group.guests.filter((p) => p.localId !== guestLocalId),
          };
        })
        .filter((group) => group.guests.length > 0),
    );
  }

  onGroupNameChange(groupLocalId: string, newName: string): void {
    this.drafts.update((list) => {
      const updated = list.map((g) => (g.localId === groupLocalId ? { ...g, name: newName } : g));
      return flagDuplicateDrafts(updated, this.existingGroups);
    });
  }

  onGuestAgeChange(guest: ImportGuestDraft, event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    guest.ageGroup = value as AgeGroup;
  }

  getDuplicateReasonLabel(group: ImportGroupDraft): string {
    switch (group.duplicateReason) {
      case 'both':
        return this.i18n.t('guests.import.duplicateBoth');
      case 'phone':
        return this.i18n.t('guests.import.duplicatePhone');
      default:
        return this.i18n.t('guests.import.duplicateName');
    }
  }

  commit(): void {
    const groupsPayload = toCommitGroupsPayload(this.drafts());
    if (groupsPayload.length === 0 || this.importableGroupCount() === 0) return;

    this.isCommitting.set(true);
    this.errorMessage.set('');

    this.guestService
      .commitImport(this.weddingId, {
        duplicatePolicy: this.duplicatePolicy(),
        groups: groupsPayload,
      })
      .subscribe({
        next: (result) => {
          this.isCommitting.set(false);
          this.imported.emit(result);
        },
        error: (err: unknown) => {
          this.isCommitting.set(false);
          this.errorMessage.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'guests.import.commitError'),
          );
        },
      });
  }

  private rebuildDraftsFromSheet(
    sheet: ParsedSpreadsheetResponse,
    mapping: Record<string, string | null>,
  ): void {
    const grouped = buildDraftsFromSpreadsheetRows(sheet.rawRows, mapping);
    this.drafts.set(flagDuplicateDrafts(grouped, this.existingGroups));
  }

  private triggerBrowserDownload(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
}
