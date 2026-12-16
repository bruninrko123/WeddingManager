import { DatePipe } from '@angular/common';
import { ChangeDetectorRef, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { combineLatest, distinctUntilChanged, map } from 'rxjs';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import {
  DOCUMENT_TYPE_LABELS,
  DocumentType,
  SUPPLIER_CATEGORY_LABELS,
  SUPPLIER_STATUS_LABELS,
  Supplier,
  SupplierCategory,
  SupplierDocument,
  SupplierStatus,
} from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierDocumentService } from '../../services/supplier-document';
import { DocumentPreviewModalComponent } from '../document-preview-modal/document-preview-modal';
import { SupplierFormComponent } from '../supplier-form/supplier-form';

/**
 * Dedicated supplier detail page with inline edit mode, quick status updates,
 * archived read-only mode, and in-app document preview.
 */
@Component({
  selector: 'app-supplier-detail',
  imports: [DatePipe, FormsModule, RouterLink, SupplierFormComponent, DocumentPreviewModalComponent],
  templateUrl: './supplier-detail.html',
  styleUrl: './supplier-detail.css',
})
export class SupplierDetailComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly supplierService = inject(SupplierService);
  private readonly documentService = inject(SupplierDocumentService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly supplier = signal<Supplier | null>(null);
  readonly documents = signal<SupplierDocument[]>([]);
  readonly isLoading = signal(false);
  readonly isLoadingDocs = signal(false);
  readonly isUpdatingStatus = signal(false);
  readonly isEditing = signal(false);
  readonly isUploading = signal(false);
  readonly isArchivingSupplier = signal(false);
  readonly confirmArchiveSupplier = signal(false);
  readonly confirmArchiveDocId = signal<string | null>(null);
  readonly errorMessage = signal('');
  readonly docErrorMessage = signal('');

  readonly previewDoc = signal<SupplierDocument | null>(null);
  readonly previewBlob = signal<Blob | null>(null);
  readonly isLoadingPreview = signal(false);
  readonly previewError = signal('');

  selectedFile: File | null = null;
  selectedDocumentType: DocumentType | '' = DocumentType.Contract;

  readonly SupplierStatus = SupplierStatus;

  readonly statusOptions: { value: SupplierStatus; label: string }[] = [
    { value: SupplierStatus.Researching, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Researching] },
    { value: SupplierStatus.Quoted, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Quoted] },
    { value: SupplierStatus.Booked, label: SUPPLIER_STATUS_LABELS[SupplierStatus.Booked] },
  ];

  readonly documentTypes: { value: DocumentType; label: string }[] = [
    { value: DocumentType.Contract, label: DOCUMENT_TYPE_LABELS[DocumentType.Contract] },
    { value: DocumentType.Invoice, label: DOCUMENT_TYPE_LABELS[DocumentType.Invoice] },
    { value: DocumentType.Receipt, label: DOCUMENT_TYPE_LABELS[DocumentType.Receipt] },
    { value: DocumentType.Proposal, label: DOCUMENT_TYPE_LABELS[DocumentType.Proposal] },
    { value: DocumentType.Other, label: DOCUMENT_TYPE_LABELS[DocumentType.Other] },
  ];

  readonly canManageSuppliers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageSuppliers'),
  );
  readonly canViewDocuments = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'ViewSupplierDocuments',
    ),
  );
  readonly canManageDocuments = computed(() =>
    this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'ManageSupplierDocuments',
    ),
  );

  constructor() {
    combineLatest([
      this.route.paramMap.pipe(
        map((params) => params.get('supplierId') ?? ''),
        distinctUntilChanged(),
      ),
      this.route.parent?.paramMap.pipe(
        map((params) => params.get('weddingId') ?? ''),
        distinctUntilChanged(),
      ) ?? this.route.paramMap.pipe(map(() => this.weddingContext.activeWeddingId() ?? '')),
    ])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(([supplierId, weddingId]) => {
        const resolvedWeddingId = weddingId || this.weddingContext.activeWeddingId() || '';
        if (resolvedWeddingId && supplierId) {
          this.isEditing.set(false);
          this.confirmArchiveSupplier.set(false);
          this.confirmArchiveDocId.set(null);
          this.closePreview();
          this.loadSupplier(resolvedWeddingId, supplierId);
        }
      });
  }

  get backQueryParams(): Record<string, string> | null {
    return this.supplier()?.isArchived ? { view: 'archived' } : null;
  }

  getStatusLabel(status: SupplierStatus): string {
    return SUPPLIER_STATUS_LABELS[status] ?? 'Researching';
  }

  getStatusClass(status: SupplierStatus): string {
    if (status === SupplierStatus.Booked) return 'badge-booked';
    if (status === SupplierStatus.Quoted) return 'badge-quoted';
    return 'badge-researching';
  }

  getCategoryLabel(category: SupplierCategory | null | undefined): string {
    return SUPPLIER_CATEGORY_LABELS[category ?? SupplierCategory.Other] ?? 'Other';
  }

  getDocTypeLabel(type: DocumentType | null): string {
    if (!type) return 'Document';
    return DOCUMENT_TYPE_LABELS[type] ?? 'Document';
  }

  /** Updates only the pipeline status from the quick selector pills in the header. */
  changeStatus(nextStatus: SupplierStatus): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || current.isArchived || !this.canManageSuppliers()) return;
    if (current.status === nextStatus || this.isUpdatingStatus()) return;

    this.isUpdatingStatus.set(true);
    this.errorMessage.set('');
    this.supplierService
      .updateSupplier(weddingId, current.id, {
        name: current.name ?? '',
        email: current.email ?? '',
        phoneNumber: current.phoneNumber ?? '',
        description: current.description ?? '',
        status: nextStatus,
        category: current.category ?? SupplierCategory.Other,
      })
      .subscribe({
        next: (updated) => {
          this.supplier.set(updated);
          this.isUpdatingStatus.set(false);
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.isUpdatingStatus.set(false);
          this.errorMessage.set('Could not update supplier status.');
          this.changeDetector.markForCheck();
        },
      });
  }

  onSupplierSaved(updated: Supplier): void {
    this.supplier.set(updated);
    this.isEditing.set(false);
    this.changeDetector.markForCheck();
  }

  /** Soft-archives the supplier and returns to the suppliers list. */
  archiveSupplier(): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || current.isArchived || !this.canManageSuppliers()) return;

    this.isArchivingSupplier.set(true);
    this.errorMessage.set('');
    this.supplierService.archiveSupplier(weddingId, current.id).subscribe({
      next: () => {
        this.isArchivingSupplier.set(false);
        this.confirmArchiveSupplier.set(false);
        void this.router.navigate(['/weddings', weddingId, 'suppliers']);
      },
      error: () => {
        this.isArchivingSupplier.set(false);
        this.confirmArchiveSupplier.set(false);
        this.errorMessage.set('Could not archive supplier.');
        this.changeDetector.markForCheck();
      },
    });
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile = input.files?.[0] ?? null;
  }

  uploadDocument(fileInput: HTMLInputElement): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || !this.selectedFile || current.isArchived || !this.canManageDocuments()) {
      return;
    }

    const docType = this.selectedDocumentType ? (Number(this.selectedDocumentType) as DocumentType) : null;
    this.isUploading.set(true);
    this.docErrorMessage.set('');

    this.documentService
      .uploadDocument(weddingId, current.id, this.selectedFile, docType)
      .subscribe({
        next: () => {
          this.isUploading.set(false);
          this.selectedFile = null;
          fileInput.value = '';
          this.loadDocuments(weddingId, current.id);
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.isUploading.set(false);
          this.docErrorMessage.set('Could not upload document. Please try again.');
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Opens the in-app document preview modal using an authenticated Blob request. */
  openPreview(doc: SupplierDocument): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || !this.canViewDocuments()) return;

    this.previewDoc.set(doc);
    this.previewBlob.set(null);
    this.previewError.set('');
    this.isLoadingPreview.set(true);

    this.documentService.downloadDocument(weddingId, current.id, doc.id).subscribe({
      next: (blob) => {
        // Ignore stale responses if the user closed or switched previews while loading.
        if (this.previewDoc()?.id !== doc.id) return;
        this.previewBlob.set(blob);
        this.isLoadingPreview.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        if (this.previewDoc()?.id !== doc.id) return;
        this.isLoadingPreview.set(false);
        this.previewError.set('Could not load document preview.');
        this.changeDetector.markForCheck();
      },
    });
  }

  closePreview(): void {
    this.previewDoc.set(null);
    this.previewBlob.set(null);
    this.isLoadingPreview.set(false);
    this.previewError.set('');
  }

  /** Downloads a document (active or archived supplier's active document) via Blob + object URL. */
  downloadDocument(doc: SupplierDocument): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || !this.canViewDocuments()) return;

    this.docErrorMessage.set('');
    this.documentService.downloadDocument(weddingId, current.id, doc.id).subscribe({
      next: (blob) => {
        const objectUrl = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = objectUrl;
        link.download = doc.fileName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        URL.revokeObjectURL(objectUrl);
      },
      error: () => {
        this.docErrorMessage.set('Could not download document.');
        this.changeDetector.markForCheck();
      },
    });
  }

  archiveDocument(docId: string): void {
    const current = this.supplier();
    const weddingId = this.weddingContext.activeWeddingId();
    if (!current || !weddingId || current.isArchived || !this.canManageDocuments()) return;

    this.docErrorMessage.set('');
    this.documentService.archiveDocument(weddingId, current.id, docId).subscribe({
      next: () => {
        this.confirmArchiveDocId.set(null);
        this.documents.update((docs) => docs.filter((d) => d.id !== docId));
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.confirmArchiveDocId.set(null);
        this.docErrorMessage.set('Could not archive document.');
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadSupplier(weddingId: string, supplierId: string): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.supplierService.getSupplier(weddingId, supplierId).subscribe({
      next: (supplier) => {
        this.supplier.set(supplier);
        this.isLoading.set(false);
        if (this.canViewDocuments()) {
          this.documents.set(supplier.documents ?? []);
          this.loadDocuments(weddingId, supplier.id);
        } else {
          this.documents.set([]);
        }
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.supplier.set(null);
        this.isLoading.set(false);
        this.errorMessage.set('Supplier could not be found or you do not have access.');
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadDocuments(weddingId: string, supplierId: string): void {
    if (!this.canViewDocuments()) {
      this.documents.set([]);
      return;
    }

    this.isLoadingDocs.set(true);
    this.docErrorMessage.set('');
    this.documentService.getDocuments(weddingId, supplierId).subscribe({
      next: (docs) => {
        this.documents.set(docs);
        this.isLoadingDocs.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingDocs.set(false);
        this.docErrorMessage.set('Could not load supplier documents.');
        this.changeDetector.markForCheck();
      },
    });
  }
}
