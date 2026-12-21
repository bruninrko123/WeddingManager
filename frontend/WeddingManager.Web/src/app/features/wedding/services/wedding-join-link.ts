import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  ApproveJoinRequestPayload,
  JoinRequestSubmission,
  ShareLinkPreview,
  WeddingJoinRequest,
  WeddingShareLink,
} from '../models/wedding-join-link';
import { WeddingMember } from '../models/wedding-member';

/**
 * HTTP client for reusable shareable wedding invite links and owner-approved join requests.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingJoinLinkService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  /** Returns the current shareable invite link status and copyable URL (Owner only). */
  getShareLink(weddingId: string): Observable<WeddingShareLink> {
    return this.http.get<WeddingShareLink>(`${this.apiUrl}/api/weddings/${weddingId}/share-link`);
  }

  /** Enables or rotates the wedding's shareable invite link (Owner only). */
  enableOrRotateShareLink(weddingId: string): Observable<WeddingShareLink> {
    return this.http.post<WeddingShareLink>(
      `${this.apiUrl}/api/weddings/${weddingId}/share-link`,
      {},
    );
  }

  /** Disables and clears the wedding's shareable invite link (Owner only). */
  disableShareLink(weddingId: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/api/weddings/${weddingId}/share-link`);
  }

  /** Public preview returning only wedding name and whether the shareable link is active. */
  previewShareLink(code: string): Observable<ShareLinkPreview> {
    return this.http.get<ShareLinkPreview>(`${this.apiUrl}/api/join-links/preview`, {
      params: { code },
    });
  }

  /** Submits a pending join request for the signed-in user (grants zero permissions until approved). */
  submitJoinRequest(code: string): Observable<JoinRequestSubmission> {
    return this.http.post<JoinRequestSubmission>(`${this.apiUrl}/api/join-links/request`, { code });
  }

  /** Lists pending join requests awaiting owner approval (Owner only). */
  getPendingJoinRequests(weddingId: string): Observable<WeddingJoinRequest[]> {
    return this.http.get<WeddingJoinRequest[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/join-requests`,
    );
  }

  /** Approves a pending join request and assigns the selected role (Owner only). */
  approveJoinRequest(
    weddingId: string,
    requestId: string,
    payload: ApproveJoinRequestPayload,
  ): Observable<WeddingMember> {
    return this.http.post<WeddingMember>(
      `${this.apiUrl}/api/weddings/${weddingId}/join-requests/${requestId}/approve`,
      payload,
    );
  }

  /** Rejects a pending join request without granting any access (Owner only). */
  rejectJoinRequest(weddingId: string, requestId: string): Observable<void> {
    return this.http.post<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/join-requests/${requestId}/reject`,
      {},
    );
  }
}
