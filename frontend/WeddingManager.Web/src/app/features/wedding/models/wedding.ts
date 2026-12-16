import { WeddingRole } from '../../../core/auth/auth.models';

export interface Wedding {
  id: string;
  name: string;
  weddingDate: string | null;
  location: string;
  currentUserRole: WeddingRole;
}

export interface CreateWedding {
  name: string;
  weddingDate: string;
  location: string;
}
