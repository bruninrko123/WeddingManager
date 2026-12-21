import {
  DocumentType,
  SupplierCategory,
  SupplierStatus,
} from '../../features/suppliers/models/supplier';
import { ExpenseStatus, ExpenseType } from '../../features/wedding/models/budget';
import { WeddingImageCategory } from '../../features/wedding/models/wedding-image';
import { I18nService } from './i18n.service';
import { TranslationKey } from './i18n.types';

export const SUPPLIER_STATUS_KEYS: Record<SupplierStatus, TranslationKey> = {
  [SupplierStatus.Researching]: 'enums.supplierStatus.researching',
  [SupplierStatus.Quoted]: 'enums.supplierStatus.quoted',
  [SupplierStatus.Booked]: 'enums.supplierStatus.booked',
};

export const SUPPLIER_CATEGORY_KEYS: Record<SupplierCategory, TranslationKey> = {
  [SupplierCategory.Venue]: 'enums.supplierCategory.venue',
  [SupplierCategory.Catering]: 'enums.supplierCategory.catering',
  [SupplierCategory.Photography]: 'enums.supplierCategory.photography',
  [SupplierCategory.FloralsAndDecor]: 'enums.supplierCategory.floralsAndDecor',
  [SupplierCategory.MusicAndDj]: 'enums.supplierCategory.musicAndDj',
  [SupplierCategory.AttireAndBeauty]: 'enums.supplierCategory.attireAndBeauty',
  [SupplierCategory.Planning]: 'enums.supplierCategory.planning',
  [SupplierCategory.Transport]: 'enums.supplierCategory.transport',
  [SupplierCategory.Other]: 'enums.supplierCategory.other',
};

export const DOCUMENT_TYPE_KEYS: Record<DocumentType, TranslationKey> = {
  [DocumentType.Contract]: 'enums.documentType.contract',
  [DocumentType.Invoice]: 'enums.documentType.invoice',
  [DocumentType.Receipt]: 'enums.documentType.receipt',
  [DocumentType.Proposal]: 'enums.documentType.proposal',
  [DocumentType.Other]: 'enums.documentType.other',
};

export const IMAGE_CATEGORY_KEYS: Record<WeddingImageCategory, TranslationKey> = {
  [WeddingImageCategory.Ceremony]: 'enums.imageCategory.ceremony',
  [WeddingImageCategory.Reception]: 'enums.imageCategory.reception',
  [WeddingImageCategory.Venue]: 'enums.imageCategory.venue',
  [WeddingImageCategory.Inspiration]: 'enums.imageCategory.inspiration',
  [WeddingImageCategory.Other]: 'enums.imageCategory.other',
};

export const EXPENSE_STATUS_KEYS: Record<ExpenseStatus, TranslationKey> = {
  [ExpenseStatus.Pending]: 'enums.expenseStatus.pending',
  [ExpenseStatus.PartiallyPaid]: 'enums.expenseStatus.partiallyPaid',
  [ExpenseStatus.Paid]: 'enums.expenseStatus.paid',
  [ExpenseStatus.Overdue]: 'enums.expenseStatus.overdue',
  [ExpenseStatus.Cancelled]: 'enums.expenseStatus.cancelled',
};

export const EXPENSE_TYPE_KEYS: Record<ExpenseType, TranslationKey> = {
  [ExpenseType.Venue]: 'enums.expenseType.venue',
  [ExpenseType.Decoration]: 'enums.expenseType.decoration',
  [ExpenseType.Food]: 'enums.expenseType.food',
  [ExpenseType.Photography]: 'enums.expenseType.photography',
  [ExpenseType.Service]: 'enums.expenseType.service',
  [ExpenseType.Other]: 'enums.expenseType.other',
};

export function getSupplierStatusLabel(i18n: I18nService, status: SupplierStatus): string {
  return i18n.t(SUPPLIER_STATUS_KEYS[status] ?? 'enums.supplierStatus.researching');
}

export function getSupplierCategoryLabel(i18n: I18nService, category: SupplierCategory): string {
  return i18n.t(SUPPLIER_CATEGORY_KEYS[category] ?? 'enums.supplierCategory.other');
}

export function getDocumentTypeLabel(i18n: I18nService, docType: DocumentType | null): string {
  if (!docType) {
    return i18n.t('enums.documentType.other');
  }
  return i18n.t(DOCUMENT_TYPE_KEYS[docType] ?? 'enums.documentType.other');
}

export function getImageCategoryLabel(i18n: I18nService, category: WeddingImageCategory): string {
  return i18n.t(IMAGE_CATEGORY_KEYS[category] ?? 'enums.imageCategory.other');
}

export function getExpenseStatusLabel(i18n: I18nService, status: ExpenseStatus): string {
  return i18n.t(EXPENSE_STATUS_KEYS[status] ?? 'enums.expenseStatus.pending');
}

export function getExpenseTypeLabel(i18n: I18nService, category: ExpenseType): string {
  return i18n.t(EXPENSE_TYPE_KEYS[category] ?? 'enums.expenseType.other');
}
