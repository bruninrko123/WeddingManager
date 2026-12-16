import { WeddingRole } from '../../../core/auth/auth.models';

/** Wedding collaborator record with their assigned `WeddingRole` and profile summary. */
export interface WeddingMember {
  userId: string;
  name: string;
  email: string;
  bio: string | null;
  hasProfileImage: boolean;
  role: WeddingRole;
  joinedAt: string;
}

/** Payload for inviting an existing registered user to a wedding. */
export interface AddWeddingMember {
  email: string;
  role: WeddingRole;
}

/** Payload for updating a wedding member's role. */
export interface UpdateWeddingMemberRole {
  role: WeddingRole;
}
