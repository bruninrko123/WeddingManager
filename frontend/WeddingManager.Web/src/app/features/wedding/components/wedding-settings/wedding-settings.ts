import { ChangeDetectorRef, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { SUPPORTED_LANGUAGES, normalizeLanguage } from '../../../../core/i18n/i18n.types';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { WeddingService } from '../../services/wedding';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingForm } from '../wedding-form/wedding-form';

/**
 * Event-level wedding settings workspace: edits celebration details and allows Owner-only deletion.
 */
@Component({
  selector: 'app-wedding-settings',
  imports: [LocalDatePipe, TranslatePipe, WeddingForm],
  templateUrl: './wedding-settings.html',
  styleUrl: './wedding-settings.css',
})
export class WeddingSettingsComponent {
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
  private readonly i18n = inject(I18nService);
  private readonly weddingService = inject(WeddingService);
  private readonly router = inject(Router);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly confirmingDeleteWedding = signal(false);
  readonly isDeletingWedding = signal(false);
  readonly detailsSavedMessage = signal('');
  readonly errorMessage = signal('');

  readonly canEditDetails = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'EditWeddingDetails',
    ),
  );
  readonly canDeleteWedding = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'DeleteWedding'),
  );

  getLanguageLabel(code: string | null | undefined): string {
    const normalized = normalizeLanguage(code);
    const match = SUPPORTED_LANGUAGES.find((option) => option.code === normalized);
    return match?.nativeLabel ?? SUPPORTED_LANGUAGES[0].nativeLabel;
  }

  /** Refreshes the active wedding context after saving wedding metadata. */
  onDetailsSaved(): void {
    this.errorMessage.set('');
    this.detailsSavedMessage.set(this.i18n.t('settings.savedNotice'));
    this.weddingContext.refreshActiveWedding().subscribe(() => {
      this.changeDetector.markForCheck();
    });
  }

  /** Permanently deletes the active wedding and returns to the weddings hub. */
  deleteWedding(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.isDeletingWedding.set(true);
    this.errorMessage.set('');
    this.weddingService.deleteWedding(weddingId).subscribe({
      next: () => {
        this.isDeletingWedding.set(false);
        this.weddingContext.clear();
        void this.router.navigate(['/weddings']);
      },
      error: (err: unknown) => {
        this.isDeletingWedding.set(false);
        this.confirmingDeleteWedding.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'settings.deleteError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }
}
