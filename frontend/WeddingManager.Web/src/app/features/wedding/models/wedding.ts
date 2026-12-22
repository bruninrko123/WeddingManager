import { WeddingRole } from '../../../core/auth/auth.models';
import { AppLanguage } from '../../../core/i18n/i18n.types';

/** Wedding summary returned by the API, including the caller's role in that wedding. */
export interface Wedding {
  id: string;
  name: string;
  weddingDate: string | null;
  location: string;
  defaultLanguage: AppLanguage;
  currentUserRole: WeddingRole;
}

/** Payload for creating or updating a wedding. */
export interface CreateWedding {
  name: string;
  weddingDate: string;
  location: string;
  defaultLanguage?: AppLanguage;
}
