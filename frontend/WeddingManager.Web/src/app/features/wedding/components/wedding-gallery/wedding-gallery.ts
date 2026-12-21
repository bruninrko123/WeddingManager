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
import { getImageCategoryLabel as resolveImageCategoryLabel } from '../../../../core/i18n/enum-labels';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UserAvatarComponent } from '../../../../shared/components/user-avatar/user-avatar';
import { WeddingImage, WeddingImageCategory } from '../../models/wedding-image';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingImageService } from '../../services/wedding-image';

/**
 * Instagram-style wedding photo gallery with category filtering, authenticated S3 Blob rendering,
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
  readonly activeCategory = signal<'all' | WeddingImageCategory>('all');
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  // Upload modal state
  readonly isUploadOpen = signal(false);
  readonly selectedFiles = signal<File[]>([]);
  readonly uploadPreviews = signal<string[]>([]);
  readonly isUploading = signal(false);
  readonly uploadError = signal('');
  uploadCategory: WeddingImageCategory = WeddingImageCategory.Other;
  uploadCaption = '';

  // Split lightbox state
  readonly selectedImageId = signal<string | null>(null);
  readonly isEditingLightbox = signal(false);
  readonly isSavingEdit = signal(false);
  readonly isDeleting = signal(false);
  readonly confirmingDelete = signal(false);
  readonly lightboxError = signal('');
  editCategory: WeddingImageCategory = WeddingImageCategory.Other;
  editCaption = '';
  replacementFile: File | null = null;

  readonly categoryValues: readonly WeddingImageCategory[] = [
    WeddingImageCategory.Ceremony,
    WeddingImageCategory.Reception,
    WeddingImageCategory.Venue,
    WeddingImageCategory.Inspiration,
    WeddingImageCategory.Other,
  ];

  readonly filterValues: readonly ('all' | WeddingImageCategory)[] = [
    'all',
    ...this.categoryValues,
  ];

  readonly canUpload = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'UploadImages'),
  );
  readonly canManage = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageImages'),
  );

  readonly filteredImages = computed(() => {
    const category = this.activeCategory();
    if (category === 'all') return this.images();
    return this.images().filter((img) => img.category === category);
  });

  readonly selectedImage = computed(() => {
    const id = this.selectedImageId();
    if (!id) return null;
    return this.filteredImages().find((img) => img.id === id) ?? this.images().find((img) => img.id === id) ?? null;
  });

  readonly selectedIndex = computed(() => {
    const id = this.selectedImageId();
    if (!id) return -1;
    return this.filteredImages().findIndex((img) => img.id === id);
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

  getCategoryLabel(category: WeddingImageCategory): string {
    return resolveImageCategoryLabel(this.i18n, category);
  }

  getFilterLabel(value: 'all' | WeddingImageCategory): string {
    return value === 'all' ? this.i18n.t('gallery.allTab') : this.getCategoryLabel(value);
  }

  canEditImage(image: WeddingImage): boolean {
    if (this.canManage()) return true;
    const userId = this.authService.currentUser()?.id;
    return !!userId && image.uploadedByUserId === userId;
  }

  openUploadModal(): void {
    this.clearUploadPreviews();
    this.selectedFiles.set([]);
    this.uploadCategory = WeddingImageCategory.Other;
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

    const category = Number(this.uploadCategory) as WeddingImageCategory;
    const caption = this.uploadCaption.trim() || null;

    forkJoin(files.map((file) => this.imageService.uploadImage(weddingId, file, category, caption)))
      .subscribe({
        next: (created) => {
          this.isUploading.set(false);
          this.images.update((list) => [...created.reverse(), ...list]);
          created.forEach((img) => this.ensureImageUrl(weddingId, img.id));
          this.closeUploadModal();
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.isUploading.set(false);
          this.uploadError.set(this.i18n.t('gallery.uploadError'));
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
    const list = this.filteredImages();
    const idx = this.selectedIndex();
    if (list.length <= 1 || idx < 0) return;
    const prev = list[(idx - 1 + list.length) % list.length];
    this.openLightbox(prev);
  }

  nextImage(): void {
    const list = this.filteredImages();
    const idx = this.selectedIndex();
    if (list.length <= 1 || idx < 0) return;
    const next = list[(idx + 1) % list.length];
    this.openLightbox(next);
  }

  startEditLightbox(image: WeddingImage): void {
    this.editCategory = image.category;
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
    const category = Number(this.editCategory) as WeddingImageCategory;
    const hadReplacement = !!this.replacementFile;

    this.imageService
      .updateImage(weddingId, image.id, category, this.editCaption, this.replacementFile)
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
        error: () => {
          this.isSavingEdit.set(false);
          this.lightboxError.set(this.i18n.t('gallery.saveError'));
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
      error: () => {
        this.isDeleting.set(false);
        this.confirmingDelete.set(false);
        this.lightboxError.set(this.i18n.t('gallery.deleteError'));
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
      error: () => {
        this.isLoading.set(false);
        this.errorMessage.set(this.i18n.t('gallery.loadError'));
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
