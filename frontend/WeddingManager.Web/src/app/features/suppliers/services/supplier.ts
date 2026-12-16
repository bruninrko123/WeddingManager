import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { CreateSupplier, Supplier, UpdateSupplier } from '../models/supplier';

@Injectable({
  providedIn: 'root',
})
export class SupplierService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  getSuppliers(weddingId: string): Observable<Supplier[]> {
    return this.http.get<Supplier[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/GetAllSuppliers`,
    );
  }

  getArchivedSuppliers(weddingId: string): Observable<Supplier[]> {
    return this.http.get<Supplier[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/GetArchivedSuppliers`,
    );
  }

  getSupplier(weddingId: string, supplierId: string): Observable<Supplier> {
    return this.http.get<Supplier>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
    );
  }

  createSupplier(weddingId: string, payload: CreateSupplier): Observable<Supplier> {
    return this.http.post<Supplier>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/CreateSupplier`,
      payload,
    );
  }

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

  archiveSupplier(weddingId: string, supplierId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
    );
  }
}
