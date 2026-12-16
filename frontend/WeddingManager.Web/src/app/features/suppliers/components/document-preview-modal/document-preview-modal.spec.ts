import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { DocumentType, SupplierDocument } from '../../models/supplier';
import { DocumentPreviewModalComponent } from './document-preview-modal';

describe('DocumentPreviewModalComponent', () => {
  const baseDoc: SupplierDocument = {
    id: 'doc-1',
    fileName: 'contract.pdf',
    documentType: DocumentType.Contract,
    uploadedAt: '2026-10-01T12:00:00Z',
  };

  let createUrlSpy: ReturnType<typeof vi.spyOn>;
  let revokeUrlSpy: ReturnType<typeof vi.spyOn>;

  beforeEach(async () => {
    createUrlSpy = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:mock-preview-url');
    revokeUrlSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});

    await TestBed.configureTestingModule({
      imports: [DocumentPreviewModalComponent],
    }).compileComponents();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('renders an iframe for PDF blobs and revokes the object URL on destroy', () => {
    const fixture = TestBed.createComponent(DocumentPreviewModalComponent);
    fixture.componentRef.setInput('document', baseDoc);
    fixture.componentRef.setInput(
      'blob',
      new Blob(['%PDF-1.4'], { type: 'application/octet-stream' }),
    );
    fixture.detectChanges();

    expect(createUrlSpy).toHaveBeenCalledTimes(1);
    expect(fixture.componentInstance.previewKind).toBe('pdf');
    expect((fixture.nativeElement as HTMLElement).querySelector('iframe')).not.toBeNull();

    fixture.destroy();
    expect(revokeUrlSpy).toHaveBeenCalledWith('blob:mock-preview-url');
  });

  it('renders an img for image documents', () => {
    const fixture = TestBed.createComponent(DocumentPreviewModalComponent);
    fixture.componentRef.setInput('document', { ...baseDoc, fileName: 'moodboard.png' });
    fixture.componentRef.setInput('blob', new Blob(['png'], { type: 'image/png' }));
    fixture.detectChanges();

    expect(fixture.componentInstance.previewKind).toBe('image');
    expect((fixture.nativeElement as HTMLElement).querySelector('img')).not.toBeNull();
  });

  it('renders unsupported fallback state for non-previewable files', () => {
    const fixture = TestBed.createComponent(DocumentPreviewModalComponent);
    fixture.componentRef.setInput('document', { ...baseDoc, fileName: 'budget.xlsx' });
    fixture.componentRef.setInput(
      'blob',
      new Blob(['xlsx'], {
        type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
      }),
    );
    fixture.detectChanges();

    expect(fixture.componentInstance.previewKind).toBe('unsupported');
    expect((fixture.nativeElement as HTMLElement).textContent).toContain(
      "Inline preview isn't supported for this file type.",
    );
  });
});
