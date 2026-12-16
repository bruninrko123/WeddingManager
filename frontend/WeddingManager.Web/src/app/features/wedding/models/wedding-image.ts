/** Gallery photo category; numeric values match backend `WeddingImageCategory`. */
export enum WeddingImageCategory {
  Ceremony = 1,
  Reception = 2,
  Venue = 3,
  Inspiration = 4,
  Other = 5,
}

export const WEDDING_IMAGE_CATEGORY_LABELS: Record<WeddingImageCategory, string> = {
  [WeddingImageCategory.Ceremony]: 'Ceremony',
  [WeddingImageCategory.Reception]: 'Reception',
  [WeddingImageCategory.Venue]: 'Venue',
  [WeddingImageCategory.Inspiration]: 'Inspiration',
  [WeddingImageCategory.Other]: 'Other',
};

/** Wedding gallery image metadata returned by `/api/weddings/{weddingId}/images`. */
export interface WeddingImage {
  id: string;
  weddingId: string;
  fileName: string;
  category: WeddingImageCategory;
  caption: string | null;
  uploadedAt: string;
  uploadedByUserId: string;
  uploadedByName: string;
  uploadedByHasProfileImage: boolean;
}
