import { DatePipe } from '@angular/common';
import { ChangeDetectorRef, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { extractApiErrorMessage } from '../../../../core/errors/api-error';
import { WeddingService } from '../../services/wedding';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingForm } from '../wedding-form/wedding-form';

/**
 * Event-level wedding settings workspace: edits celebration details and allows Owner-only deletion.
 */
@Component({
  selector: 'app-wedding-settings',
  imports: [DatePipe, WeddingForm],
  templateUrl: './wedding-settings.html',
  styleUrl: './wedding-settings.css',
})
export class WeddingSettingsComponent {
  readonly weddingContext = inject(WeddingContextService);
  readonly permissionService = inject(WeddingPermissionService);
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

  /** Refreshes the active wedding context after saving wedding metadata. */
  onDetailsSaved(): void {
    this.errorMessage.set('');
    this.detailsSavedMessage.set('Wedding details updated.');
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
        this.errorMessage.set(extractApiErrorMessage(err, 'Could not delete this wedding.'));
        this.changeDetector.markForCheck();
      },
    });
  }
}
