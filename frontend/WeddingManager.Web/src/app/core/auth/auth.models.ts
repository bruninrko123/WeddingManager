export enum WeddingRole {
  Owner = 1,
  Partner = 2,
  Planner = 3,
  Member = 4,
}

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
  | 'ManageMembers';

export interface AuthUser {
  id: string;
  name: string;
  email: string;
}

export interface AuthResponse {
  token: string;
  user: AuthUser;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  name: string;
  email: string;
  password: string;
}
