import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import {
  AttendanceSettings,
  CommitGuestImportRequest,
  CommitGuestImportResult,
  GuestCustomField,
  GuestExportFilters,
  GuestExportFormat,
  GuestGroupResponse,
  GuestWorkspaceResponse,
  ParsedSpreadsheetResponse,
  PublicConfirmResponse,
  SetInviteSentRequest,
  SubmitPublicConfirmRequest,
  UpdateAttendanceSettingsRequest,
  UpdateGuestStatusRequest,
  UpsertGuestCustomFieldRequest,
  UpsertGuestGroupRequest,
} from '../models/guest-attendance.models';

@Injectable({
  providedIn: 'root',
})
export class GuestAttendanceService {
  private readonly http = inject(HttpClient);
  private readonly apiBase = environment.apiUrl;

  private baseUrl(weddingId: string): string {
    return `${this.apiBase}/api/weddings/${encodeURIComponent(weddingId)}/guests`;
  }

  getWorkspace(weddingId: string): Observable<GuestWorkspaceResponse> {
    return this.http.get<GuestWorkspaceResponse>(this.baseUrl(weddingId));
  }

  createGroup(weddingId: string, body: UpsertGuestGroupRequest): Observable<GuestGroupResponse> {
    return this.http.post<GuestGroupResponse>(`${this.baseUrl(weddingId)}/groups`, body);
  }

  updateGroup(
    weddingId: string,
    groupId: string,
    body: UpsertGuestGroupRequest,
  ): Observable<GuestGroupResponse> {
    return this.http.put<GuestGroupResponse>(
      `${this.baseUrl(weddingId)}/groups/${encodeURIComponent(groupId)}`,
      body,
    );
  }

  deleteGroup(weddingId: string, groupId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.baseUrl(weddingId)}/groups/${encodeURIComponent(groupId)}`,
    );
  }

  rotateConfirmCode(weddingId: string, groupId: string): Observable<GuestGroupResponse> {
    return this.http.post<GuestGroupResponse>(
      `${this.baseUrl(weddingId)}/groups/${encodeURIComponent(groupId)}/rotate-code`,
      {},
    );
  }

  setInviteSent(
    weddingId: string,
    groupId: string,
    body: SetInviteSentRequest,
  ): Observable<GuestGroupResponse> {
    return this.http.patch<GuestGroupResponse>(
      `${this.baseUrl(weddingId)}/groups/${encodeURIComponent(groupId)}/sent`,
      body,
    );
  }

  updateGuestStatus(
    weddingId: string,
    groupId: string,
    guestId: string,
    body: UpdateGuestStatusRequest,
  ): Observable<GuestGroupResponse> {
    return this.http.patch<GuestGroupResponse>(
      `${this.baseUrl(weddingId)}/groups/${encodeURIComponent(groupId)}/guests/${encodeURIComponent(guestId)}/status`,
      body,
    );
  }

  getSettings(weddingId: string): Observable<AttendanceSettings> {
    return this.http.get<AttendanceSettings>(`${this.baseUrl(weddingId)}/settings`);
  }

  updateSettings(
    weddingId: string,
    body: UpdateAttendanceSettingsRequest,
  ): Observable<AttendanceSettings> {
    return this.http.put<AttendanceSettings>(`${this.baseUrl(weddingId)}/settings`, body);
  }

  createCustomField(
    weddingId: string,
    body: UpsertGuestCustomFieldRequest,
  ): Observable<GuestCustomField> {
    return this.http.post<GuestCustomField>(`${this.baseUrl(weddingId)}/custom-fields`, body);
  }

  updateCustomField(
    weddingId: string,
    fieldId: string,
    body: UpsertGuestCustomFieldRequest,
  ): Observable<GuestCustomField> {
    return this.http.put<GuestCustomField>(
      `${this.baseUrl(weddingId)}/custom-fields/${encodeURIComponent(fieldId)}`,
      body,
    );
  }

  deleteCustomField(weddingId: string, fieldId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.baseUrl(weddingId)}/custom-fields/${encodeURIComponent(fieldId)}`,
    );
  }

  getPublicConfirm(code: string): Observable<PublicConfirmResponse> {
    return this.http.get<PublicConfirmResponse>(
      `${this.apiBase}/api/confirm/${encodeURIComponent(code)}`,
    );
  }

  submitPublicConfirm(
    code: string,
    body: SubmitPublicConfirmRequest,
  ): Observable<PublicConfirmResponse> {
    return this.http.post<PublicConfirmResponse>(
      `${this.apiBase}/api/confirm/${encodeURIComponent(code)}`,
      body,
    );
  }

  parseImportFile(weddingId: string, file: File): Observable<ParsedSpreadsheetResponse> {
    const formData = new FormData();
    formData.append('file', file, file.name);
    return this.http.post<ParsedSpreadsheetResponse>(
      `${this.baseUrl(weddingId)}/import/parse`,
      formData,
    );
  }

  commitImport(
    weddingId: string,
    body: CommitGuestImportRequest,
  ): Observable<CommitGuestImportResult> {
    return this.http.post<CommitGuestImportResult>(
      `${this.baseUrl(weddingId)}/import/commit`,
      body,
    );
  }

  downloadTemplate(weddingId: string, format: GuestExportFormat): Observable<Blob> {
    const params = new HttpParams().set('format', format);
    return this.http.get(`${this.baseUrl(weddingId)}/import/template`, {
      params,
      responseType: 'blob',
    });
  }

  exportGuests(
    weddingId: string,
    format: GuestExportFormat,
    filters?: GuestExportFilters,
  ): Observable<Blob> {
    let params = new HttpParams().set('format', format);
    if (filters?.status && filters.status !== 'all') {
      params = params.set('status', filters.status);
    }
    if (filters?.delivery && filters.delivery !== 'all') {
      params = params.set('delivery', filters.delivery);
    }
    if (filters?.side && filters.side !== 'all') {
      params = params.set('side', filters.side);
    }
    if (filters?.dietaryOnly) {
      params = params.set('dietaryOnly', 'true');
    }
    return this.http.get(`${this.baseUrl(weddingId)}/export`, {
      params,
      responseType: 'blob',
    });
  }
}
