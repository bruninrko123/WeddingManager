import { WeddingRole } from '../../../core/auth/auth.models';
import { AppLanguage } from '../../../core/i18n/i18n.types';

/** Approval status values matching backend `JoinRequestStatus`. */
export enum JoinRequestStatus {
  Pending = 1,
  Approved = 2,
  Rejected = 3,
}

export interface WeddingShareLink {
  weddingId: string;
  isEnabled: boolean;
  shareUrl: string | null;
  updatedAt: string | null;
}

export interface ShareLinkPreview {
  weddingName: string;
  isActive: boolean;
  defaultLanguage?: AppLanguage;
}

export interface JoinRequestSubmission {
  requestId: string;
  weddingId: string;
  weddingName: string;
  status: JoinRequestStatus;
  requestedAt: string;
}

export interface WeddingJoinRequest {
  id: string;
  weddingId: string;
  userId: string;
  userName: string;
  userEmail: string;
  hasProfileImage: boolean;
  status: JoinRequestStatus;
  requestedAt: string;
}

export interface ApproveJoinRequestPayload {
  role: WeddingRole;
}
