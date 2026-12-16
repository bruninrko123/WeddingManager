import { WeddingRole } from '../../../core/auth/auth.models';

/** Wedding summary returned by the API, including the caller's role in that wedding. */
export interface Wedding {
  id: string;
  name: string;
  weddingDate: string | null;
  location: string;
  currentUserRole: WeddingRole;
}

/** Payload for creating or updating a wedding. */
export interface CreateWedding {
  name: string;
  weddingDate: string;
  location: string;
}
