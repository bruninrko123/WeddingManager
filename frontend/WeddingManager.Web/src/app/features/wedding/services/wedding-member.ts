import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AddWeddingMember,
  UpdateWeddingMemberRole,
  WeddingMember,
} from '../models/wedding-member';

@Injectable({
  providedIn: 'root',
})
export class WeddingMemberService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  getMembers(weddingId: string): Observable<WeddingMember[]> {
    return this.http.get<WeddingMember[]>(`${this.apiUrl}/api/weddings/${weddingId}/members`);
  }

  addMember(weddingId: string, payload: AddWeddingMember): Observable<WeddingMember> {
    return this.http.post<WeddingMember>(
      `${this.apiUrl}/api/weddings/${weddingId}/members`,
      payload,
    );
  }

  updateMemberRole(
    weddingId: string,
    userId: string,
    payload: UpdateWeddingMemberRole,
  ): Observable<WeddingMember> {
    return this.http.put<WeddingMember>(
      `${this.apiUrl}/api/weddings/${weddingId}/members/${userId}`,
      payload,
    );
  }

  removeMember(weddingId: string, userId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/api/weddings/${weddingId}/members/${userId}`);
  }
}
