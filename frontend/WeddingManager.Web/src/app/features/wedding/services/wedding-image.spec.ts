import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { vi } from 'vitest';

import { WeddingImageService } from './wedding-image';
import { WeddingImageCategory } from '../models/wedding-image';
import { environment } from '../../../../environments/environment';

describe('WeddingImageService', () => {
  let service: WeddingImageService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(WeddingImageService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    vi.restoreAllMocks();
  });

  it('lists images with optional category filter', () => {
    const weddingId = 'w-1';
    service.getImages(weddingId, WeddingImageCategory.Venue).subscribe((images) => {
      expect(images.length).toBe(1);
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/images?category=3`,
    );
    expect(req.request.method).toBe('GET');
    req.flush([
      {
        id: 'img-1',
        weddingId,
        fileName: 'venue.jpg',
        category: WeddingImageCategory.Venue,
        caption: 'Terrace light',
        uploadedAt: '2026-01-01T00:00:00Z',
        uploadedByUserId: 'u-1',
        uploadedByName: 'Bruno',
        uploadedByHasProfileImage: false,
      },
    ]);
  });

  it('uploads an image with category and caption using FormData', () => {
    const weddingId = 'w-1';
    const file = new File(['hello'], 'ceremony.jpg', { type: 'image/jpeg' });
    service
      .uploadImage(weddingId, file, WeddingImageCategory.Ceremony, 'Aisle florals')
      .subscribe((created) => {
        expect(created.id).toBe('img-2');
      });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/${weddingId}/images/upload`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body instanceof FormData).toBe(true);
    expect((req.request.body as FormData).get('category')).toBe('1');
    expect((req.request.body as FormData).get('caption')).toBe('Aisle florals');
    req.flush({
      id: 'img-2',
      weddingId,
      fileName: 'ceremony.jpg',
      category: WeddingImageCategory.Ceremony,
      caption: 'Aisle florals',
      uploadedAt: '2026-01-01T00:00:00Z',
      uploadedByUserId: 'u-1',
      uploadedByName: 'Bruno',
      uploadedByHasProfileImage: false,
    });
  });

  it('caches authenticated image Blob object URLs and revokes them on clearAll/delete', () => {
    const createSpy = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:mock-gallery-1');
    const revokeSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});

    let firstUrl: string | null = null;
    service.getImageUrl('w-1', 'img-1').subscribe((url) => {
      firstUrl = url;
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/w-1/images/img-1/content`,
    );
    req.flush(new Blob(['img-bytes'], { type: 'image/jpeg' }));
    expect(firstUrl).toBe('blob:mock-gallery-1');
    expect(createSpy).toHaveBeenCalledTimes(1);

    let cachedUrl: string | null = null;
    service.getImageUrl('w-1', 'img-1').subscribe((url) => {
      cachedUrl = url;
    });
    expect(cachedUrl).toBe('blob:mock-gallery-1');
    httpMock.expectNone(`${environment.apiUrl}/api/weddings/w-1/images/img-1/content`);

    service.deleteImage('w-1', 'img-1').subscribe();
    const deleteReq = httpMock.expectOne(`${environment.apiUrl}/api/weddings/w-1/images/img-1`);
    expect(deleteReq.request.method).toBe('DELETE');
    deleteReq.flush(null);

    expect(revokeSpy).toHaveBeenCalledWith('blob:mock-gallery-1');
  });
});
