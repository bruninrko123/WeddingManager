import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, OnDestroy, inject } from '@angular/core';
import { Observable, catchError, map, of, shareReplay, tap } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { WeddingImage, WeddingImageCategory } from '../models/wedding-image';

/**
 * HTTP client and authenticated Blob object-URL cache for `/api/weddings/{weddingId}/images`.
 */
@Injectable({
  providedIn: 'root',
})
export class WeddingImageService implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  private readonly cache = new Map<string, string | null>();
  private readonly inFlight = new Map<string, Observable<string | null>>();

  /** Lists wedding gallery images, optionally filtered by category. */
  getImages(
    weddingId: string,
    category?: WeddingImageCategory | 'all',
  ): Observable<WeddingImage[]> {
    let params = new HttpParams();
    if (category && category !== 'all') {
      params = params.set('category', String(category));
    }
    return this.http.get<WeddingImage[]>(`${this.apiUrl}/api/weddings/${weddingId}/images`, {
      params,
    });
  }

  /** Uploads a new gallery image with optional category and caption. */
  uploadImage(
    weddingId: string,
    file: File,
    category: WeddingImageCategory,
    caption: string | null,
  ): Observable<WeddingImage> {
    const formData = new FormData();
    formData.append('file', file);
    formData.append('category', String(category));
    if (caption && caption.trim()) {
      formData.append('caption', caption.trim());
    }
    return this.http.post<WeddingImage>(
      `${this.apiUrl}/api/weddings/${weddingId}/images/upload`,
      formData,
    );
  }

  /** Updates image metadata and/or replaces the underlying photo in S3. */
  updateImage(
    weddingId: string,
    imageId: string,
    category: WeddingImageCategory,
    caption: string | null,
    replacementFile?: File | null,
  ): Observable<WeddingImage> {
    const formData = new FormData();
    formData.append('category', String(category));
    formData.append('caption', caption?.trim() ?? '');
    if (replacementFile) {
      formData.append('file', replacementFile);
    }
    return this.http.put<WeddingImage>(
      `${this.apiUrl}/api/weddings/${weddingId}/images/${imageId}`,
      formData,
    );
  }

  /** Deletes a gallery image and revokes its cached object URL if present. */
  deleteImage(weddingId: string, imageId: string): Observable<void> {
    return this.http
      .delete<void>(`${this.apiUrl}/api/weddings/${weddingId}/images/${imageId}`)
      .pipe(tap(() => this.invalidate(imageId)));
  }

  /** Fetches and caches an authenticated Blob object URL for rendering a private S3 gallery photo. */
  getImageUrl(weddingId: string, imageId: string): Observable<string | null> {
    if (!weddingId || !imageId) return of(null);
    if (this.cache.has(imageId)) {
      return of(this.cache.get(imageId) ?? null);
    }

    const pending = this.inFlight.get(imageId);
    if (pending) return pending;

    const request$ = this.http
      .get(`${this.apiUrl}/api/weddings/${weddingId}/images/${imageId}/content`, {
        responseType: 'blob',
      })
      .pipe(
        map((blob) => (blob && blob.size > 0 ? URL.createObjectURL(blob) : null)),
        tap((url) => {
          const previous = this.cache.get(imageId);
          if (previous) {
            URL.revokeObjectURL(previous);
          }
          this.cache.set(imageId, url);
          this.inFlight.delete(imageId);
        }),
        catchError(() => {
          this.cache.set(imageId, null);
          this.inFlight.delete(imageId);
          return of(null);
        }),
        shareReplay(1),
      );

    this.inFlight.set(imageId, request$);
    return request$;
  }

  /** Revokes and clears a single cached gallery image URL (e.g., after replacing the file). */
  invalidate(imageId: string): void {
    const existing = this.cache.get(imageId);
    if (existing) {
      URL.revokeObjectURL(existing);
    }
    this.cache.delete(imageId);
    this.inFlight.delete(imageId);
  }

  /** Revokes all cached object URLs (called on sign-out or destroy). */
  clearAll(): void {
    for (const url of this.cache.values()) {
      if (url) {
        URL.revokeObjectURL(url);
      }
    }
    this.cache.clear();
    this.inFlight.clear();
  }

  ngOnDestroy(): void {
    this.clearAll();
  }
}
