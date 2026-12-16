import { DatePipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  inject,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  DOCUMENT_TYPE_LABELS,
  DocumentType,
  SUPPLIER_STATUS_LABELS,
  Supplier,
  SupplierDocument,
  SupplierStatus,
} from '../../models/supplier';
import { SupplierService } from '../../services/supplier';
import { SupplierDocumentService } from '../../services/supplier-document';

/**
 * Slide-in supplier detail drawer showing contact info, archive actions, and permission-gated documents.
 */
@Component({
  selector: 'app-supplier-drawer',
  imports: [DatePipe, FormsModule],
  templateUrl: './supplier-drawer.html',
  styleUrl: './supplier-drawer.css',
})
export class SupplierDrawerComponent implements OnChanges {
  private readonly supplierService = inject(SupplierService);
  private readonly documentService = inject(SupplierDocumentService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input({ required: true }) weddingId!: string;
  @Input() supplier: Supplier | null = null;
  @Input() canManageSuppliers = false;
  @Input() canViewDocuments = false;
  @Input() canManageDocuments = false;

  @Output() closed = new EventEmitter<void>();
  @Output() editRequested = new EventEmitter<Supplier>();
  @Output() archived = new EventEmitter<string>();
  @Output() documentsChanged = new EventEmitter<void>();

  documents: SupplierDocument[] = [];
  isLoadingDocs = false;
  isUploading = false;
  isArchivingSupplier = false;
  confirmArchiveSupplier = false;
  confirmArchiveDocId: string | null = null;
  selectedFile: File | null = null;
  selectedDocumentType: DocumentType | '' = DocumentType.Contract;
  errorMessage = '';

  readonly documentTypes: { value: DocumentType; label: string }[] = [
    { value: DocumentType.Contract, label: DOCUMENT_TYPE_LABELS[DocumentType.Contract] },
    { value: DocumentType.Invoice, label: DOCUMENT_TYPE_LABELS[DocumentType.Invoice] },
    { value: DocumentType.Receipt, label: DOCUMENT_TYPE_LABELS[DocumentType.Receipt] },
    { value: DocumentType.Proposal, label: DOCUMENT_TYPE_LABELS[DocumentType.Proposal] },
    { value: DocumentType.Other, label: DOCUMENT_TYPE_LABELS[DocumentType.Other] },
  ];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['supplier'] || changes['canViewDocuments']) {
      this.confirmArchiveSupplier = false;
      this.confirmArchiveDocId = null;
      this.selectedFile = null;
      this.errorMessage = '';
      this.loadDocuments();
    }
  }

  getStatusLabel(status: SupplierStatus): string {
    return SUPPLIER_STATUS_LABELS[status] ?? 'Researching';
  }

  getStatusClass(status: SupplierStatus): string {
    if (status === SupplierStatus.Booked) return 'badge-booked';
    if (status === SupplierStatus.Quoted) return 'badge-quoted';
    return 'badge-researching';
  }

  getDocTypeLabel(type: DocumentType | null): string {
    if (!type) return 'Document';
    return DOCUMENT_TYPE_LABELS[type] ?? 'Document';
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile = input.files?.[0] ?? null;
  }

  /** Uploads the selected file for an active supplier when `canManageDocuments` is granted. */
  uploadDocument(fileInput: HTMLInputElement): void {
    // Archived suppliers are read-only; document mutations are blocked.
    if (!this.supplier || !this.selectedFile || this.supplier.isArchived || !this.canManageDocuments) {
      return;
    }

    const docType = this.selectedDocumentType ? (Number(this.selectedDocumentType) as DocumentType) : null;
    this.isUploading = true;
    this.errorMessage = '';

    this.documentService
      .uploadDocument(this.weddingId, this.supplier.id, this.selectedFile, docType)
      .subscribe({
        next: () => {
          this.isUploading = false;
          this.selectedFile = null;
          fileInput.value = '';
          this.loadDocuments();
          this.documentsChanged.emit();
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.isUploading = false;
          this.errorMessage = 'Could not upload document. Please try again.';
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Downloads a document blob and triggers a browser save via a temporary object URL. */
  downloadDocument(doc: SupplierDocument): void {
    if (!this.supplier || this.supplier.isArchived) return;
    this.errorMessage = '';

    this.documentService.downloadDocument(this.weddingId, this.supplier.id, doc.id).subscribe({
      next: (blob) => {
        // Trigger a client-side file download and immediately revoke the temporary blob URL.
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
        this.errorMessage = 'Could not download document.';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Soft-archives a document on an active supplier when `canManageDocuments` is granted. */
  archiveDocument(docId: string): void {
    if (!this.supplier || this.supplier.isArchived || !this.canManageDocuments) return;

    this.errorMessage = '';
    this.documentService.archiveDocument(this.weddingId, this.supplier.id, docId).subscribe({
      next: () => {
        this.confirmArchiveDocId = null;
        this.documents = this.documents.filter((d) => d.id !== docId);
        this.documentsChanged.emit();
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.confirmArchiveDocId = null;
        this.errorMessage = 'Could not archive document.';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Soft-archives the currently viewed supplier when `canManageSuppliers` is granted. */
  archiveSupplier(): void {
    if (!this.supplier || this.supplier.isArchived || !this.canManageSuppliers) return;

    const supplierId = this.supplier.id;
    this.isArchivingSupplier = true;
    this.errorMessage = '';

    this.supplierService.archiveSupplier(this.weddingId, supplierId).subscribe({
      next: () => {
        this.isArchivingSupplier = false;
        this.confirmArchiveSupplier = false;
        this.archived.emit(supplierId);
      },
      error: () => {
        this.isArchivingSupplier = false;
        this.confirmArchiveSupplier = false;
        this.errorMessage = 'Could not archive supplier.';
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadDocuments(): void {
    // Omit documents entirely when the user's role lacks ViewSupplierDocuments (e.g. Member).
    if (!this.supplier || !this.canViewDocuments) {
      this.documents = [];
      return;
    }

    // Archived suppliers are read-only and excluded from active supplier queries on the backend,
    // so display the document list already attached to the archived supplier payload.
    if (this.supplier.isArchived) {
      this.documents = this.supplier.documents ?? [];
      return;
    }

    this.isLoadingDocs = true;
    this.documentService.getDocuments(this.weddingId, this.supplier.id).subscribe({
      next: (docs) => {
        this.documents = docs;
        this.isLoadingDocs = false;
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.documents = this.supplier?.documents ?? [];
        this.isLoadingDocs = false;
        this.errorMessage = 'Could not load documents.';
        this.changeDetector.markForCheck();
      },
    });
  }
}
