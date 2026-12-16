import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CreateSupplier, Supplier, UpdateSupplier } from '../models/supplier';

/**
 * HTTP client for supplier CRUD, archived listing, and soft-archiving.
 */
@Injectable({
  providedIn: 'root',
})
export class SupplierService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  /** Lists active (non-archived) suppliers for a wedding. */
  getSuppliers(weddingId: string): Observable<Supplier[]> {
    return this.http.get<Supplier[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/GetAllSuppliers`,
    );
  }

  /** Lists soft-archived suppliers for a wedding. */
  getArchivedSuppliers(weddingId: string): Observable<Supplier[]> {
    return this.http.get<Supplier[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/GetArchivedSuppliers`,
    );
  }

  /** Fetches a single active supplier by ID. */
  getSupplier(weddingId: string, supplierId: string): Observable<Supplier> {
    return this.http.get<Supplier>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
    );
  }

  /** Creates a new supplier in the wedding. */
  createSupplier(weddingId: string, payload: CreateSupplier): Observable<Supplier> {
    return this.http.post<Supplier>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/CreateSupplier`,
      payload,
    );
  }

  /** Updates an active supplier's details or pipeline status. */
  updateSupplier(
    weddingId: string,
    supplierId: string,
    payload: UpdateSupplier,
  ): Observable<Supplier> {
    return this.http.put<Supplier>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
      payload,
    );
  }

  /** Soft-archives a supplier. */
  archiveSupplier(weddingId: string, supplierId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
    );
  }
}
