import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { UserAvatarService } from '../../../../core/account/user-avatar.service';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { AuthService } from '../../../../core/auth/auth.service';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { WeddingImage, WeddingImageCategory } from '../../models/wedding-image';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingImageService } from '../../services/wedding-image';
import { WeddingGalleryComponent } from './wedding-gallery';

describe('WeddingGalleryComponent', () => {
  const weddingId = 'w-1';
  const ownerId = 'u-owner';

  const sampleImages: WeddingImage[] = [
    {
      id: 'img-1',
      weddingId,
      fileName: 'venue.jpg',
      category: WeddingImageCategory.Venue,
      caption: 'Garden ceremony lawn',
      uploadedAt: '2026-01-01T12:00:00Z',
      uploadedByUserId: ownerId,
      uploadedByName: 'Alice Owner',
      uploadedByHasProfileImage: false,
    },
    {
      id: 'img-2',
      weddingId,
      fileName: 'florals.jpg',
      category: WeddingImageCategory.Inspiration,
      caption: 'Centerpiece palette',
      uploadedAt: '2026-01-02T12:00:00Z',
      uploadedByUserId: ownerId,
      uploadedByName: 'Alice Owner',
      uploadedByHasProfileImage: false,
    },
  ];

  let fixture: ComponentFixture<WeddingGalleryComponent>;
  let component: WeddingGalleryComponent;
  let imageServiceSpy: {
    getImages: ReturnType<typeof vi.fn>;
    getImageUrl: ReturnType<typeof vi.fn>;
    uploadImage: ReturnType<typeof vi.fn>;
    updateImage: ReturnType<typeof vi.fn>;
    deleteImage: ReturnType<typeof vi.fn>;
    invalidate: ReturnType<typeof vi.fn>;
  };

  beforeEach(async () => {
    imageServiceSpy = {
      getImages: vi.fn().mockReturnValue(of(sampleImages)),
      getImageUrl: vi.fn().mockReturnValue(of('blob:mock-photo')),
      uploadImage: vi.fn().mockImplementation((_wId, file, category, caption) =>
        of({
          id: 'img-new',
          weddingId,
          fileName: file.name,
          category,
          caption,
          uploadedAt: '2026-01-03T12:00:00Z',
          uploadedByUserId: ownerId,
          uploadedByName: 'Alice Owner',
          uploadedByHasProfileImage: false,
        }),
      ),
      updateImage: vi.fn().mockImplementation((_wId, imageId, category, caption) =>
        of({
          ...sampleImages[0],
          id: imageId,
          category,
          caption,
        }),
      ),
      deleteImage: vi.fn().mockReturnValue(of(undefined)),
      invalidate: vi.fn(),
    };

    await TestBed.configureTestingModule({
      imports: [WeddingGalleryComponent],
      providers: [
        provideRouter([]),
        { provide: WeddingImageService, useValue: imageServiceSpy },
        {
          provide: WeddingContextService,
          useValue: {
            activeWeddingId: signal<string | null>(weddingId),
            currentUserRole: signal<WeddingRole | null>(WeddingRole.Owner),
          },
        },
        {
          provide: AuthService,
          useValue: {
            currentUser: signal({ id: ownerId, name: 'Alice Owner', email: 'alice@example.com' }),
            isAuthenticated: signal(false),
          },
        },
        {
          provide: UserAvatarService,
          useValue: {
            version: signal(0),
            getAvatarUrl: vi.fn().mockReturnValue(of(null)),
            getInitials: vi.fn().mockReturnValue('AO'),
          },
        },
      ],
    }).compileComponents();

    await TestBed.inject(I18nService).setLanguage('en');
    fixture = TestBed.createComponent(WeddingGalleryComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders no filter toolbar and shows photos directly in the grid without category badges', () => {
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('.gallery-toolbar')).toBeNull();
    expect(el.querySelector('.pill-group')).toBeNull();

    const tiles = el.querySelectorAll('.gallery-tile');
    expect(tiles.length).toBe(2);
    expect(el.querySelector('.tile-cat')).toBeNull();
    expect(el.textContent).toContain('Garden ceremony lawn');
    expect(el.textContent).toContain('Centerpiece palette');
  });

  it('omits the category select from the upload modal and uploads with WeddingImageCategory.Other', () => {
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:preview-1');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});

    component.openUploadModal();
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('#upload-category')).toBeNull();

    const file = new File(['bytes'], 'rings.jpg', { type: 'image/jpeg' });
    component.selectedFiles.set([file]);
    component.uploadCaption = 'Golden rings';
    component.submitUpload();

    expect(imageServiceSpy.uploadImage).toHaveBeenCalledWith(
      weddingId,
      file,
      WeddingImageCategory.Other,
      'Golden rings',
    );
  });

  it('omits category badges and selects in the lightbox and preserves original category on edit', () => {
    component.openLightbox(sampleImages[0]);
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('.lightbox-body .badge')).toBeNull();

    component.startEditLightbox(sampleImages[0]);
    fixture.detectChanges();

    expect(el.querySelector('#edit-category')).toBeNull();

    component.editCaption = 'Updated garden lawn caption';
    component.saveLightboxEdit(sampleImages[0]);

    expect(imageServiceSpy.updateImage).toHaveBeenCalledWith(
      weddingId,
      sampleImages[0].id,
      WeddingImageCategory.Venue,
      'Updated garden lawn caption',
      null,
    );
  });
});
