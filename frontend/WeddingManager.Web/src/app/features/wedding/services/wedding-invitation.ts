import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AcceptInvitationResponse,
  CreateWeddingInvitation,
  InvitationPreview,
  WeddingInvitation,
} from '../models/wedding-invitation';

/**
 * HTTP client for email-locked wedding invitations (create, list pending, resend, revoke, preview, accept).
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingInvitationService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  /** Lists active, unexpired pending invitations for `weddingId`. */
  getPendingInvitations(weddingId: string): Observable<WeddingInvitation[]> {
    return this.http.get<WeddingInvitation[]>(
      `${this.apiUrl}/api/weddings/${weddingId}/invitations`,
    );
  }

  /** Creates a new email-locked invitation and returns a copyable invite URL. */
  createInvitation(
    weddingId: string,
    payload: CreateWeddingInvitation,
  ): Observable<WeddingInvitation> {
    return this.http.post<WeddingInvitation>(
      `${this.apiUrl}/api/weddings/${weddingId}/invitations`,
      payload,
    );
  }

  /** Rotates an invitation's token, extends expiry, and resends the invite email. */
  resendInvitation(weddingId: string, invitationId: string): Observable<WeddingInvitation> {
    return this.http.post<WeddingInvitation>(
      `${this.apiUrl}/api/weddings/${weddingId}/invitations/${invitationId}/resend`,
      {},
    );
  }

  /** Revokes a pending invitation so its link can no longer be used. */
  revokeInvitation(weddingId: string, invitationId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/invitations/${invitationId}`,
    );
  }

  /** Fetches public metadata for an invitation token. */
  previewInvitation(token: string): Observable<InvitationPreview> {
    return this.http.get<InvitationPreview>(`${this.apiUrl}/api/invitations/preview`, {
      params: { token },
    });
  }

  /** Accepts a pending invitation for the currently authenticated user. */
  acceptInvitation(token: string): Observable<AcceptInvitationResponse> {
    return this.http.post<AcceptInvitationResponse>(`${this.apiUrl}/api/invitations/accept`, {
      token,
    });
  }
}
