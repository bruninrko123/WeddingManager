import { WeddingRole } from '../../../core/auth/auth.models';

export interface WeddingMember {
  userId: string;
  name: string;
  email: string;
  role: WeddingRole;
  joinedAt: string;
}

export interface AddWeddingMember {
  email: string;
  role: WeddingRole;
}

export interface UpdateWeddingMemberRole {
  role: WeddingRole;
}
