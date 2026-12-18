import { WeddingRole } from '../../../core/auth/auth.models';

export type InvitationStatus = 'Pending' | 'Accepted' | 'Revoked' | 'Expired';

export interface CreateWeddingInvitation {
  email: string;
  role: WeddingRole;
}

export interface WeddingInvitation {
  id: string;
  weddingId: string;
  email: string;
  role: WeddingRole;
  invitedByName: string;
  createdAt: string;
  expiresAt: string;
  inviteUrl?: string | null;
  emailDelivered?: boolean | null;
}

export interface InvitationPreview {
  weddingName: string;
  inviterName: string;
  invitedEmail: string;
  role: WeddingRole;
  expiresAt: string;
  status: InvitationStatus;
  hasExistingAccount: boolean;
}

export interface AcceptInvitationResponse {
  weddingId: string;
  role: WeddingRole;
}
