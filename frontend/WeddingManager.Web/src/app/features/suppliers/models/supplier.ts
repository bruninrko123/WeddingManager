/** Supplier pipeline stage; numeric values match backend `SupplierStatus`. */
export enum SupplierStatus {
  Researching = 1,
  Quoted = 2,
  Booked = 3,
}

/** Supplier category; numeric values match backend `SupplierCategory`. */
export enum SupplierCategory {
  Venue = 1,
  Catering = 2,
  Photography = 3,
  FloralsAndDecor = 4,
  MusicAndDj = 5,
  AttireAndBeauty = 6,
  Planning = 7,
  Transport = 8,
  Other = 9,
}

/** Supplier document category; numeric values match backend `DocumentType`. */
export enum DocumentType {
  Contract = 1,
  Invoice = 2,
  Receipt = 3,
  Proposal = 4,
  Other = 5,
}

/** Active document summary attached to a supplier. */
export interface SupplierDocument {
  id: string;
  fileName: string;
  documentType: DocumentType | null;
  uploadedAt: string;
}

/** Supplier record returned by the API (with `documents` omitted if caller lacks `ViewSupplierDocuments`). */
export interface Supplier {
  id: string;
  weddingId: string;
  name: string | null;
  email: string | null;
  phoneNumber: string | null;
  description: string | null;
  status: SupplierStatus;
  category: SupplierCategory;
  createdAt: string;
  isArchived: boolean;
  archivedAt: string | null;
  documents: SupplierDocument[];
}

/** Payload for creating a supplier. */
export interface CreateSupplier {
  name: string;
  email: string;
  phoneNumber: string;
  description: string;
  status: SupplierStatus;
  category: SupplierCategory;
}

/** Payload for updating an active supplier. */
export interface UpdateSupplier {
  name: string;
  email: string;
  phoneNumber: string;
  description: string;
  status: SupplierStatus;
  category: SupplierCategory;
}

/** Display labels keyed by `SupplierStatus`. */
export const SUPPLIER_STATUS_LABELS: Record<SupplierStatus, string> = {
  [SupplierStatus.Researching]: 'Researching',
  [SupplierStatus.Quoted]: 'Quoted',
  [SupplierStatus.Booked]: 'Booked',
};

/** Display labels keyed by `SupplierCategory`. */
export const SUPPLIER_CATEGORY_LABELS: Record<SupplierCategory, string> = {
  [SupplierCategory.Venue]: 'Venue',
  [SupplierCategory.Catering]: 'Catering',
  [SupplierCategory.Photography]: 'Photography & Video',
  [SupplierCategory.FloralsAndDecor]: 'Florals & Decor',
  [SupplierCategory.MusicAndDj]: 'Music & DJ',
  [SupplierCategory.AttireAndBeauty]: 'Attire & Beauty',
  [SupplierCategory.Planning]: 'Planning & Coordination',
  [SupplierCategory.Transport]: 'Transport',
  [SupplierCategory.Other]: 'Other',
};

/** Display labels keyed by `DocumentType`. */
export const DOCUMENT_TYPE_LABELS: Record<DocumentType, string> = {
  [DocumentType.Contract]: 'Contract',
  [DocumentType.Invoice]: 'Invoice',
  [DocumentType.Receipt]: 'Receipt',
  [DocumentType.Proposal]: 'Proposal',
  [DocumentType.Other]: 'Other',
};
