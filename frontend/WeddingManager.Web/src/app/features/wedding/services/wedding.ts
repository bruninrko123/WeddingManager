import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

import { environment } from '../../../../environments/environment';
import { CreateWedding, Wedding } from '../models/wedding';
/**
 * HTTP client for `/api/Wedding/*` CRUD endpoints.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingService {
  private http = inject(HttpClient);

  private apiUrl = environment.apiUrl;

  /** Fetches a single wedding along with the current user's role. */
  getWedding(weddingId: string): Observable<Wedding> {
    return this.http.get<Wedding>(`${this.apiUrl}/api/Wedding/GetWeddingById/${weddingId}`);
  }

  /** Lists all weddings the authenticated user belongs to. */
  getAllWeddings(): Observable<Wedding[]> {
    return this.http.get<Wedding[]>(`${this.apiUrl}/api/Wedding/GetAllWeddings`);
  }

  /** Creates a wedding and returns its generated ID. */
  createWedding(wedding: CreateWedding): Observable<{ id: string }> {
    return this.http.post<{ id: string }>(`${this.apiUrl}/api/Wedding/CreateWedding`, wedding);
  }

  /** Updates a wedding's name, date, and location. */
  updateWedding(weddingId: string, wedding: CreateWedding): Observable<void> {
    return this.http.put<void>(`${this.apiUrl}/api/Wedding/UpdateWedding/${weddingId}`, wedding);
  }

  /** Permanently deletes a wedding (Owner only). */
  deleteWedding(weddingId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/api/Wedding/DeleteWedding/${weddingId}`);
  }
}
