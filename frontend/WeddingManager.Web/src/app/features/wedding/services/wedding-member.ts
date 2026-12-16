import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AddWeddingMember,
  UpdateWeddingMemberRole,
  WeddingMember,
} from '../models/wedding-member';

/**
 * HTTP client for wedding member listing, invitations, role updates, and removals.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingMemberService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  /** Lists all members belonging to `weddingId`. */
  getMembers(weddingId: string): Observable<WeddingMember[]> {
    return this.http.get<WeddingMember[]>(`${this.apiUrl}/api/weddings/${weddingId}/members`);
  }

  /** Invites an existing user by email with the requested role. */
  addMember(weddingId: string, payload: AddWeddingMember): Observable<WeddingMember> {
    return this.http.post<WeddingMember>(
      `${this.apiUrl}/api/weddings/${weddingId}/members`,
      payload,
    );
  }

  /** Changes a member's role within the actor's hierarchy permissions. */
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

  /** Removes a member from `weddingId`. */
  removeMember(weddingId: string, userId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/api/weddings/${weddingId}/members/${userId}`);
  }
}
