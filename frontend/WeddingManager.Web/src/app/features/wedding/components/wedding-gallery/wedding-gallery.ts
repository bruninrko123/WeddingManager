import { Component, computed, inject } from '@angular/core';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../../services/wedding-context.service';

/** Placeholder workspace view for the upcoming Wedding Gallery (backend `WeddingImageController` ready). */
@Component({
  selector: 'app-wedding-gallery',
  templateUrl: './wedding-gallery.html',
  styleUrl: './wedding-gallery.css',
})
export class WeddingGalleryComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly permissionService = inject(WeddingPermissionService);

  // Permission signals prepared for gating upload/manage actions once gallery UI is wired.
  readonly canUpload = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'UploadImages'),
  );
  readonly canManage = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageImages'),
  );
}
