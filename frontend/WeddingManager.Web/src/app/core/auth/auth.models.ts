import type { AppLanguage } from '../i18n/i18n.types';

/** Per-wedding membership roles; numeric values match backend `WeddingRole`. */
export enum WeddingRole {
  Owner = 1,
  Partner = 2,
  Planner = 3,
  Member = 4,
}

/** Fine-grained per-wedding capabilities matching backend `WeddingPermission`. */
export type WeddingPermission =
  | 'ViewWedding'
  | 'EditWeddingDetails'
  | 'DeleteWedding'
  | 'ManageTasks'
  | 'DeleteTasks'
  | 'ViewSuppliers'
  | 'ManageSuppliers'
  | 'ViewSupplierDocuments'
  | 'ManageSupplierDocuments'
  | 'UploadImages'
  | 'ManageImages'
  | 'ManageBudget'
  | 'ManageMembers'
  | 'AssignTasks'
  | 'ViewGuests'
  | 'ManageGuests';

/** Authenticated user profile returned by `/api/auth/*` and `/api/account/*`. */
export interface AuthUser {
  id: string;
  name: string;
  email: string;
  bio?: string | null;
  hasProfileImage?: boolean;
  preferredLanguage?: AppLanguage;
}

/** Session payload returned after login or registration. */
export interface AuthResponse {
  token: string;
  user: AuthUser;
}

/** Credentials payload for `POST /api/auth/login`. */
export interface LoginRequest {
  email: string;
  password: string;
}

/** Registration payload for `POST /api/auth/register`. */
export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
  preferredLanguage?: AppLanguage;
}

/** Generic message response returned by password reset endpoints. */
export interface MessageResponse {
  message: string;
}

/** Request payload for `POST /api/auth/forgot-password`. */
export interface ForgotPasswordRequest {
  email: string;
}

/** Request payload for `POST /api/auth/reset-password`. */
export interface ResetPasswordRequest {
  token: string;
  newPassword: string;
}
