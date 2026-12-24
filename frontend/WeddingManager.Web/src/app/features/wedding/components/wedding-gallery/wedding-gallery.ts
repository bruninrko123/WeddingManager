import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  HostListener,
  OnDestroy,
  OnInit,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { AuthService } from '../../../../core/auth/auth.service';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { extractLocalizedApiErrorMessage } from '../../../../core/errors/api-error';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { WeddingImage, WeddingImageCategory } from '../../models/wedding-image';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingImageService } from '../../services/wedding-image';

/**
 * Filter-free Instagram-style wedding photo gallery with authenticated S3 Blob rendering,
 * multi-photo upload, and split lightbox viewer with edit/replace/delete controls.
 */
@Component({
  selector: 'app-wedding-gallery',
  imports: [LocalDatePipe, TranslatePipe, FormsModule, UserAvatarComponent],
  templateUrl: './wedding-gallery.html',
  styleUrl: './wedding-gallery.css',
})
export class WeddingGalleryComponent implements OnInit, OnDestroy {
  readonly weddingContext = inject(WeddingContextService);
  private readonly i18n = inject(I18nService);
  private readonly imageService = inject(WeddingImageService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly authService = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly images = signal<WeddingImage[]>([]);
  readonly imageUrls = signal<Record<string, string | null>>({});
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  // Upload modal state
  readonly isUploadOpen = signal(false);
  readonly selectedFiles = signal<File[]>([]);
  readonly uploadPreviews = signal<string[]>([]);
  readonly isUploading = signal(false);
  readonly uploadError = signal('');
  uploadCaption = '';

  // Split lightbox state
  readonly selectedImageId = signal<string | null>(null);
  readonly isEditingLightbox = signal(false);
  readonly isSavingEdit = signal(false);
  readonly isDeleting = signal(false);
  readonly confirmingDelete = signal(false);
  readonly lightboxError = signal('');
  editCaption = '';
  replacementFile: File | null = null;

  readonly canUpload = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'UploadImages'),
  );
  readonly canManage = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageImages'),
  );

  readonly selectedImage = computed(() => {
    const id = this.selectedImageId();
    if (!id) return null;
    return this.images().find((img) => img.id === id) ?? null;
  });

  readonly selectedIndex = computed(() => {
    const id = this.selectedImageId();
    if (!id) return -1;
    return this.images().findIndex((img) => img.id === id);
  });

  constructor() {
    effect(() => {
      const weddingId = this.weddingContext.activeWeddingId();
      if (!weddingId) {
        this.images.set([]);
        this.imageUrls.set({});
        return;
      }
      this.closeLightbox();
      this.loadImages(weddingId);
    });
  }

  ngOnInit(): void {
    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        if (params.get('upload') === '1' && this.canUpload()) {
          this.openUploadModal();
          void this.router.navigate([], {
            relativeTo: this.route,
            queryParams: { upload: null },
            queryParamsHandling: 'merge',
            replaceUrl: true,
          });
        }
      });
  }

  ngOnDestroy(): void {
    this.clearUploadPreviews();
  }

  @HostListener('document:keydown', ['$event'])
  onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      if (this.isUploadOpen()) {
        this.closeUploadModal();
        return;
      }
      if (this.selectedImageId()) {
        this.closeLightbox();
        return;
      }
    }

    if (this.selectedImageId() && !this.isEditingLightbox()) {
      if (event.key === 'ArrowRight') {
        this.nextImage();
      } else if (event.key === 'ArrowLeft') {
        this.prevImage();
      }
    }
  }

  canEditImage(image: WeddingImage): boolean {
    if (this.canManage()) return true;
    const userId = this.authService.currentUser()?.id;
    return !!userId && image.uploadedByUserId === userId;
  }

  openUploadModal(): void {
    this.clearUploadPreviews();
    this.selectedFiles.set([]);
    this.uploadCaption = '';
    this.uploadError.set('');
    this.isUploadOpen.set(true);
  }

  closeUploadModal(): void {
    this.clearUploadPreviews();
    this.selectedFiles.set([]);
    this.uploadError.set('');
    this.isUploadOpen.set(false);
  }

  onFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    this.clearUploadPreviews();
    this.selectedFiles.set(files);
    this.uploadError.set('');
    this.uploadPreviews.set(files.map((file) => URL.createObjectURL(file)));
  }

  submitUpload(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    const files = this.selectedFiles();
    if (!weddingId || !files.length || this.isUploading()) return;

    this.isUploading.set(true);
    this.uploadError.set('');

    const caption = this.uploadCaption.trim() || null;

    forkJoin(
      files.map((file) =>
        this.imageService.uploadImage(weddingId, file, WeddingImageCategory.Other, caption),
      ),
    )
      .subscribe({
        next: (created) => {
          this.isUploading.set(false);
          this.images.update((list) => [...created.reverse(), ...list]);
          created.forEach((img) => this.ensureImageUrl(weddingId, img.id));
          this.closeUploadModal();
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isUploading.set(false);
          this.uploadError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'gallery.uploadError'),
          );
          this.loadImages(weddingId);
          this.changeDetector.markForCheck();
        },
      });
  }

  openLightbox(image: WeddingImage): void {
    this.selectedImageId.set(image.id);
    this.isEditingLightbox.set(false);
    this.confirmingDelete.set(false);
    this.lightboxError.set('');
    this.replacementFile = null;
  }

  closeLightbox(): void {
    this.selectedImageId.set(null);
    this.isEditingLightbox.set(false);
    this.confirmingDelete.set(false);
    this.lightboxError.set('');
    this.replacementFile = null;
  }

  prevImage(): void {
    const list = this.images();
    const idx = this.selectedIndex();
    if (list.length <= 1 || idx < 0) return;
    const prev = list[(idx - 1 + list.length) % list.length];
    this.openLightbox(prev);
  }

  nextImage(): void {
    const list = this.images();
    const idx = this.selectedIndex();
    if (list.length <= 1 || idx < 0) return;
    const next = list[(idx + 1) % list.length];
    this.openLightbox(next);
  }

  startEditLightbox(image: WeddingImage): void {
    this.editCaption = image.caption ?? '';
    this.replacementFile = null;
    this.lightboxError.set('');
    this.confirmingDelete.set(false);
    this.isEditingLightbox.set(true);
  }

  onReplacementFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.replacementFile = input.files?.[0] ?? null;
  }

  saveLightboxEdit(image: WeddingImage): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || this.isSavingEdit()) return;

    this.isSavingEdit.set(true);
    this.lightboxError.set('');
    const hadReplacement = !!this.replacementFile;

    this.imageService
      .updateImage(weddingId, image.id, image.category, this.editCaption, this.replacementFile)
      .subscribe({
        next: (updated) => {
          this.isSavingEdit.set(false);
          this.isEditingLightbox.set(false);
          this.replacementFile = null;
          this.images.update((list) => list.map((item) => (item.id === updated.id ? updated : item)));
          if (hadReplacement) {
            this.imageService.invalidate(updated.id);
            this.imageUrls.update((urls) => {
              const copy = { ...urls };
              delete copy[updated.id];
              return copy;
            });
            this.ensureImageUrl(weddingId, updated.id);
          }
          this.changeDetector.markForCheck();
        },
        error: (err: unknown) => {
          this.isSavingEdit.set(false);
          this.lightboxError.set(
            extractLocalizedApiErrorMessage(err, this.i18n, 'gallery.saveError'),
          );
          this.changeDetector.markForCheck();
        },
      });
  }

  deleteImage(image: WeddingImage): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || this.isDeleting()) return;

    this.isDeleting.set(true);
    this.lightboxError.set('');
    this.imageService.deleteImage(weddingId, image.id).subscribe({
      next: () => {
        this.isDeleting.set(false);
        this.images.update((list) => list.filter((item) => item.id !== image.id));
        this.imageUrls.update((urls) => {
          const copy = { ...urls };
          delete copy[image.id];
          return copy;
        });
        this.closeLightbox();
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isDeleting.set(false);
        this.confirmingDelete.set(false);
        this.lightboxError.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'gallery.deleteError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadImages(weddingId: string): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.imageService.getImages(weddingId).subscribe({
      next: (items) => {
        this.images.set(items);
        this.isLoading.set(false);
        items.forEach((img) => this.ensureImageUrl(weddingId, img.id));
        this.changeDetector.markForCheck();
      },
      error: (err: unknown) => {
        this.isLoading.set(false);
        this.errorMessage.set(
          extractLocalizedApiErrorMessage(err, this.i18n, 'gallery.loadError'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  private ensureImageUrl(weddingId: string, imageId: string): void {
    if (imageId in this.imageUrls()) return;
    this.imageService
      .getImageUrl(weddingId, imageId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((url) => {
        this.imageUrls.update((curr) => ({ ...curr, [imageId]: url }));
        this.changeDetector.markForCheck();
      });
  }

  private clearUploadPreviews(): void {
    for (const url of this.uploadPreviews()) {
      URL.revokeObjectURL(url);
    }
    this.uploadPreviews.set([]);
  }
}
