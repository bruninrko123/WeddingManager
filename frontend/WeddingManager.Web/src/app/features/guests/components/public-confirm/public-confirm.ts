import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { extractApiError, localizeParsedApiError } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { LanguageSwitcherComponent } from '../../../../shared/components/language-switcher/language-switcher';
import {
  AttendanceStatus,
  PublicConfirmGuest,
  PublicConfirmResponse,
} from '../../models/guest-attendance.models';
import { GuestAttendanceService } from '../../services/guest-attendance.service';
import { formatDateOnlyForLang } from '../../utils/guest-message.utils';

interface DraftConfirmGuest extends PublicConfirmGuest {
  showDietary: boolean;
}

type ConfirmViewState = 'loading' | 'invalid' | 'form' | 'readonly' | 'receipt';

@Component({
  selector: 'app-public-confirm',
  imports: [FormsModule, TranslatePipe, LanguageSwitcherComponent],
  templateUrl: './public-confirm.html',
  styleUrl: './public-confirm.css',
})
export class PublicConfirmComponent implements OnInit {
  private readonly guestService = inject(GuestAttendanceService);
  private readonly route = inject(ActivatedRoute);
  readonly i18n = inject(I18nService);

  readonly AttendanceStatus = AttendanceStatus;

  readonly code = this.route.snapshot.paramMap.get('code')?.trim() ?? '';
  readonly viewState = signal<ConfirmViewState>('loading');
  readonly data = signal<PublicConfirmResponse | null>(null);
  readonly draftGuests = signal<DraftConfirmGuest[]>([]);
  readonly guestNote = signal('');
  readonly isSubmitting = signal(false);
  readonly errorMessage = signal('');

  readonly greetingName = computed(() => {
    const d = this.data();
    return d?.contactName?.trim() || d?.groupName || '';
  });

  readonly formattedWeddingDate = computed(() =>
    formatDateOnlyForLang(this.data()?.weddingDate, this.i18n.language()),
  );

  readonly formattedDeadline = computed(() =>
    formatDateOnlyForLang(this.data()?.confirmDeadline, this.i18n.language()),
  );

  readonly hasPendingGuests = computed(() =>
    this.draftGuests().some((g) => g.attendanceStatus === AttendanceStatus.Pending),
  );

  ngOnInit(): void {
    if (!this.code) {
      this.viewState.set('invalid');
      return;
    }

    this.guestService.getPublicConfirm(this.code).subscribe({
      next: (res) => {
        void this.i18n.applyDefaultLanguageIfGuestUnset(res.defaultLanguage);
        this.applyResponse(res);
        this.viewState.set(res.canEdit ? 'form' : 'readonly');
      },
      error: (err: unknown) => {
        const parsed = extractApiError(err, this.i18n.t('confirm.invalidBody'));
        if (parsed.status === 404) {
          this.viewState.set('invalid');
          return;
        }
        this.errorMessage.set(
          localizeParsedApiError(
            parsed,
            (key, params) => this.i18n.t(key, params),
            this.i18n.language(),
            'confirm.invalidBody',
          ),
        );
        this.viewState.set('invalid');
      },
    });
  }

  toggleGuestStatus(guestId: string, chosen: AttendanceStatus): void {
    this.draftGuests.update((list) =>
      list.map((g) => {
        if (g.id !== guestId) return g;
        // Tapping the active choice returns to undecided (supports partial family saves).
        const nextStatus = g.attendanceStatus === chosen ? AttendanceStatus.Pending : chosen;
        return { ...g, attendanceStatus: nextStatus };
      }),
    );
  }

  confirmAll(): void {
    this.draftGuests.update((list) =>
      list.map((g) => ({ ...g, attendanceStatus: AttendanceStatus.Confirmed })),
    );
  }

  updateGuestName(guestId: string, fullName: string): void {
    this.draftGuests.update((list) =>
      list.map((g) => (g.id === guestId ? { ...g, fullName } : g)),
    );
  }

  updateDietaryNotes(guestId: string, dietaryNotes: string): void {
    this.draftGuests.update((list) =>
      list.map((g) => (g.id === guestId ? { ...g, dietaryNotes } : g)),
    );
  }

  openDietary(guestId: string): void {
    this.draftGuests.update((list) =>
      list.map((g) => (g.id === guestId ? { ...g, showDietary: true } : g)),
    );
  }

  saveResponse(): void {
    if (this.isSubmitting()) return;
    this.isSubmitting.set(true);
    this.errorMessage.set('');

    this.guestService
      .submitPublicConfirm(this.code, {
        guestNote: this.guestNote().trim() || null,
        guests: this.draftGuests().map((g) => ({
          id: g.id,
          attendanceStatus: g.attendanceStatus,
          fullName: g.isPlusOne ? g.fullName.trim() : undefined,
          dietaryNotes: g.dietaryNotes?.trim() ?? '',
        })),
      })
      .subscribe({
        next: (res) => {
          this.isSubmitting.set(false);
          this.applyResponse(res);
          this.viewState.set('receipt');
        },
        error: (err: unknown) => {
          this.isSubmitting.set(false);
          const parsed = extractApiError(err, this.i18n.t('confirm.saveError'));
          this.errorMessage.set(
            localizeParsedApiError(
              parsed,
              (key, params) => this.i18n.t(key, params),
              this.i18n.language(),
              'confirm.saveError',
            ),
          );
          if (parsed.status === 404) {
            this.viewState.set('invalid');
          }
        },
      });
  }

  changeResponse(): void {
    if (!this.data()?.canEdit) return;
    this.errorMessage.set('');
    this.viewState.set('form');
  }

  private applyResponse(res: PublicConfirmResponse): void {
    this.data.set(res);
    this.guestNote.set(res.guestNote ?? '');
    this.draftGuests.set(
      res.guests.map((g) => ({
        ...g,
        showDietary: !!g.dietaryNotes?.trim(),
      })),
    );
  }
}
