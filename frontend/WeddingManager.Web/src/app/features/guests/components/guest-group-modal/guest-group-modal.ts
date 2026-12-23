import { Component, EventEmitter, Input, OnInit, Output, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  AgeGroup,
  GuestCustomField,
  GuestGroupResponse,
  GuestInput,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';

interface DraftGuestRow {
  localId: string;
  id?: string;
  fullName: string;
  ageGroup: AgeGroup;
  isPlusOne: boolean;
  dietaryNotes: string;
}

@Component({
  selector: 'app-guest-group-modal',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './guest-group-modal.html',
  styleUrl: './guest-group-modal.css',
})
export class GuestGroupModalComponent implements OnInit {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly i18n = inject(I18nService);

  @Input({ required: true }) weddingId!: string;
  @Input() group: GuestGroupResponse | null = null;
  @Input() customFields: GuestCustomField[] = [];

  @Output() closed = new EventEmitter<void>();
  @Output() saved = new EventEmitter<GuestGroupResponse>();
  @Output() deleted = new EventEmitter<string>();

  readonly AgeGroup = AgeGroup;

  name = '';
  contactName = '';
  phone = '';
  email = '';
  side = '';
  customValues: Record<string, string> = {};
  guestRows: DraftGuestRow[] = [];

  readonly isSaving = signal(false);
  readonly isDeleting = signal(false);
  readonly showDeleteConfirm = signal(false);
  readonly errorMessage = signal('');

  ngOnInit(): void {
    if (this.group) {
      this.name = this.group.name;
      this.contactName = this.group.contactName ?? '';
      this.phone = this.group.phone ?? '';
      this.email = this.group.email ?? '';
      this.side = this.group.side ?? '';
      this.customValues = { ...(this.group.customValues ?? {}) };
      this.guestRows = this.group.guests.map((g) => ({
        localId: g.id,
        id: g.id,
        fullName: g.fullName,
        ageGroup: g.ageGroup,
        isPlusOne: g.isPlusOne,
        dietaryNotes: g.dietaryNotes ?? '',
      }));
    } else {
      this.guestRows = [this.newRow(false)];
    }

    for (const field of this.customFields) {
      if (this.customValues[field.key] === undefined) {
        this.customValues[field.key] = '';
      }
    }
  }

  get isEditing(): boolean {
    return this.group !== null;
  }

  addPerson(): void {
    this.guestRows = [...this.guestRows, this.newRow(false)];
  }

  addPlusOne(): void {
    this.guestRows = [...this.guestRows, this.newRow(true)];
  }

  removeRow(localId: string): void {
    if (this.guestRows.length <= 1) return;
    this.guestRows = this.guestRows.filter((r) => r.localId !== localId);
  }

  onAgeChange(row: DraftGuestRow, event: Event): void {
    const val = Number((event.target as HTMLSelectElement).value);
    row.ageGroup = val as AgeGroup;
  }

  save(): void {
    const trimmedName = this.name.trim();
    if (!trimmedName) {
      this.errorMessage.set(this.i18n.t('guests.modal.nameRequired'));
      return;
    }

    const cleanedGuests: GuestInput[] = this.guestRows
      .filter((r) => r.isPlusOne || r.fullName.trim().length > 0)
      .map((r) => ({
        id: r.id ?? null,
        fullName: r.fullName.trim(),
        ageGroup: r.ageGroup,
        isPlusOne: r.isPlusOne,
        dietaryNotes: r.dietaryNotes.trim() || null,
      }));

    if (cleanedGuests.length === 0) {
      this.errorMessage.set(this.i18n.t('guests.modal.guestRequired'));
      return;
    }

    const cleanedCustom: Record<string, string> = {};
    for (const field of this.customFields) {
      const value = (this.customValues[field.key] ?? '').trim();
      if (value) {
        cleanedCustom[field.key] = value;
      }
    }

    const payload = {
      name: trimmedName,
      contactName: this.contactName.trim() || null,
      phone: this.phone.trim() || null,
      email: this.email.trim() || null,
      side: this.side.trim() || null,
      customValues: cleanedCustom,
      guests: cleanedGuests,
    };

    this.errorMessage.set('');
    this.isSaving.set(true);

    const req$ = this.group
      ? this.guestService.updateGroup(this.weddingId, this.group.id, payload)
      : this.guestService.createGroup(this.weddingId, payload);

    req$.subscribe({
      next: (res) => {
        this.isSaving.set(false);
        this.saved.emit(res);
      },
      error: (err: unknown) => {
        this.isSaving.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.modal.saveError'),
        );
      },
    });
  }

  confirmDelete(): void {
    if (!this.group || this.isDeleting()) return;
    this.isDeleting.set(true);
    const id = this.group.id;
    this.guestService.deleteGroup(this.weddingId, id).subscribe({
      next: () => {
        this.isDeleting.set(false);
        this.deleted.emit(id);
      },
      error: (err: unknown) => {
        this.isDeleting.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'guests.modal.saveError'),
        );
      },
    });
  }

  private newRow(isPlusOne: boolean): DraftGuestRow {
    return {
      localId: `tmp-${Math.random().toString(36).slice(2, 9)}`,
      fullName: '',
      ageGroup: AgeGroup.Adult,
      isPlusOne,
      dietaryNotes: '',
    };
  }
}
