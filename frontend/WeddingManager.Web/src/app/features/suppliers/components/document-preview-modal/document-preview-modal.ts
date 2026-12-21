import {
  Component,
  HostListener,
  OnChanges,
  OnDestroy,
  SimpleChanges,
  inject,
  input,
  output,
} from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { getDocumentTypeLabel } from '../../../../core/i18n/enum-labels';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { LocalDatePipe } from '../../../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { DocumentType, SupplierDocument } from '../../models/supplier';

export type PreviewKind = 'pdf' | 'image' | 'unsupported';

const EXTENSION_MIME_MAP: Record<string, string> = {
  pdf: 'application/pdf',
  png: 'image/png',
  jpg: 'image/jpeg',
  jpeg: 'image/jpeg',
  gif: 'image/gif',
  webp: 'image/webp',
};

/**
 * In-app modal viewer for supplier PDFs and images fetched via authenticated Blob requests.
 */
@Component({
  selector: 'app-document-preview-modal',
  imports: [LocalDatePipe, TranslatePipe],
  templateUrl: './document-preview-modal.html',
  styleUrl: './document-preview-modal.css',
})
export class DocumentPreviewModalComponent implements OnChanges, OnDestroy {
  private readonly sanitizer = inject(DomSanitizer);
  private readonly i18n = inject(I18nService);

  readonly document = input.required<SupplierDocument>();
  readonly blob = input<Blob | null>(null);
  readonly isLoading = input(false);
  readonly errorMessage = input('');

  readonly closed = output<void>();
  readonly downloadRequested = output<SupplierDocument>();

  previewKind: PreviewKind = 'unsupported';
  safeUrl: SafeResourceUrl | null = null;
  private rawObjectUrl: string | null = null;

  @HostListener('document:keydown.escape')
  onEscape(): void {
    this.close();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['blob'] || changes['document']) {
      this.rebuildPreviewUrl();
    }
  }

  ngOnDestroy(): void {
    this.revokeObjectUrl();
  }

  getDocTypeLabel(type: DocumentType | null): string {
    return getDocumentTypeLabel(this.i18n, type);
  }

  close(): void {
    this.revokeObjectUrl();
    this.closed.emit();
  }

  onBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.close();
    }
  }

  requestDownload(): void {
    this.downloadRequested.emit(this.document());
  }

  private rebuildPreviewUrl(): void {
    this.revokeObjectUrl();

    const currentBlob = this.blob();
    const doc = this.document();
    if (!currentBlob || !doc) {
      this.previewKind = 'unsupported';
      return;
    }

    const mimeType = this.resolveMimeType(currentBlob.type, doc.fileName);
    if (mimeType === 'application/pdf') {
      this.previewKind = 'pdf';
    } else if (mimeType.startsWith('image/')) {
      this.previewKind = 'image';
    } else {
      this.previewKind = 'unsupported';
      return;
    }

    // Wrap generic binary blobs with the resolved MIME type so browsers render PDFs inline.
    const typedBlob =
      currentBlob.type === mimeType
        ? currentBlob
        : new Blob([currentBlob], { type: mimeType });
    this.rawObjectUrl = URL.createObjectURL(typedBlob);
    this.safeUrl = this.sanitizer.bypassSecurityTrustResourceUrl(this.rawObjectUrl);
  }

  private resolveMimeType(blobType: string, fileName: string): string {
    const normalized = (blobType || '').split(';')[0].trim().toLowerCase();
    if (normalized && normalized !== 'application/octet-stream') {
      return normalized;
    }

    const ext = fileName.split('.').pop()?.toLowerCase() ?? '';
    return EXTENSION_MIME_MAP[ext] ?? normalized;
  }

  private revokeObjectUrl(): void {
    if (this.rawObjectUrl) {
      URL.revokeObjectURL(this.rawObjectUrl);
      this.rawObjectUrl = null;
    }
    this.safeUrl = null;
  }
}
