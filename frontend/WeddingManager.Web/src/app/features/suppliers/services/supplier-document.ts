import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { DocumentType, SupplierDocument } from '../models/supplier';

/**
 * HTTP client for supplier document listing, multipart upload, blob download, and archiving.
 */
@Injectable({
  providedIn: 'root',
})
export class SupplierDocumentService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  /** Lists active documents for a supplier. */
  getDocuments(weddingId: string, supplierId: string): Observable<SupplierDocument[]> {
    return this.http.get<SupplierDocument[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}/documents/GetSupplierDocuments`,
    );
  }

  /** Uploads a file as multipart form data with an optional `DocumentType`. */
  uploadDocument(
    weddingId: string,
    supplierId: string,
    file: File,
    documentType?: DocumentType | null,
  ): Observable<{ documentId: string }> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    if (documentType) {
      formData.append('documentType', String(documentType));
    }

    return this.http.post<{ documentId: string }>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}/documents/UploadSupplierDocument`,
      formData,
    );
  }

  /** Downloads a document as a binary `Blob` for browser file saving. */
  downloadDocument(weddingId: string, supplierId: string, documentId: string): Observable<Blob> {
    return this.http.get(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}/documents/${documentId}/download`,
      { responseType: 'blob' },
    );
  }

  /** Soft-archives a supplier document. */
  archiveDocument(weddingId: string, supplierId: string, documentId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}/documents/${documentId}`,
    );
  }
}
