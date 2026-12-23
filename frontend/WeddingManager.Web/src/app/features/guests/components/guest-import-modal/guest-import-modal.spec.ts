import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AgeGroup, CommitGuestImportResult, GuestGroupResponse } from '../../models/guest-attendance.models';
import { GuestImportModalComponent } from './guest-import-modal';

function makeExistingGroup(): GuestGroupResponse {
  return {
    id: 'g1',
    weddingId: 'w1',
    name: 'Oliveira Family',
    phone: '+55 11 99999-1111',
    confirmCode: 'code-1',
    customValues: {},
    createdAt: '2026-12-01T10:00:00Z',
    guests: [
      {
        id: 'p1',
        fullName: 'Carlos Oliveira',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: 1,
        isPlusOne: false,
        displayOrder: 0,
      },
    ],
  };
}

describe('GuestImportModalComponent', () => {
  function setup() {
    TestBed.configureTestingModule({
      imports: [GuestImportModalComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    const fixture = TestBed.createComponent(GuestImportModalComponent);
    fixture.componentInstance.weddingId = 'w1';
    fixture.componentInstance.existingGroups = [makeExistingGroup()];
    fixture.detectChanges();
    const httpMock = TestBed.inject(HttpTestingController);
    return { fixture, httpMock };
  }

  it('parses file, remaps columns client-side without re-upload, toggles duplicate policy, and commits', () => {
    const { fixture, httpMock } = setup();
    const cmp = fixture.componentInstance;
    let emitted: CommitGuestImportResult | undefined;
    cmp.imported.subscribe((res) => (emitted = res));

    const file = new File(['dummy'], 'guests.xlsx', {
      type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet',
    });
    cmp.handleFileSelected(file);

    const parseReq = httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests/import/parse'));
    expect(parseReq.request.method).toBe('POST');
    parseReq.flush({
      headers: ['Family', 'Guest', 'Age'],
      suggestedMapping: { group: 'Family', guest_name: 'Guest', age_group: 'Age' },
      rawRows: [
        { Family: 'Oliveira Family', Guest: 'Carlos Oliveira', Age: 'Adult' },
        { Family: 'Silva', Guest: 'Lucas Silva', Age: 'Adult' },
        { Family: 'Silva', Guest: 'Pedro Silva', Age: 'Child' },
      ],
      warnings: [],
      totalRowCount: 3,
    });
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text.toLowerCase()).not.toContain('rsvp');
    expect(cmp.step()).toBe('preview');
    expect(cmp.duplicateCount()).toBe(1);
    expect(cmp.importableGroupCount()).toBe(1);

    // Toggle to keep duplicates
    cmp.duplicatePolicy.set('create');
    fixture.detectChanges();
    expect(cmp.importableGroupCount()).toBe(2);

    // Remap column client-side — zero extra HTTP request
    cmp.onMappingChange('group', 'Guest');
    fixture.detectChanges();
    expect(cmp.drafts().length).toBe(3);

    // Commit
    cmp.commit();
    const commitReq = httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests/import/commit'));
    expect(commitReq.request.method).toBe('POST');
    expect(commitReq.request.body.duplicatePolicy).toBe('create');
    commitReq.flush({
      createdGroupsCount: 3,
      createdGuestsCount: 3,
      skippedGroupsCount: 0,
      summary: {
        totalGroups: 4,
        sentGroups: 0,
        invitedCount: 4,
        confirmedCount: 0,
        pendingCount: 4,
        declinedCount: 0,
        confirmedAdults: 0,
        confirmedChildren: 0,
        confirmedInfants: 0,
        dietaryNotesCount: 0,
      },
    });

    expect(emitted?.createdGroupsCount).toBe(3);
    httpMock.verify();
  });

  it('supports Quick Paste flow and template download', () => {
    const { fixture, httpMock } = setup();
    const cmp = fixture.componentInstance;

    cmp.setSourceTab('paste');
    cmp.pasteText.set('Oliveira Family: Carlos, Maria\nLucas +1');
    cmp.previewQuickPaste();
    fixture.detectChanges();

    expect(cmp.step()).toBe('preview');
    expect(cmp.drafts().length).toBe(2);
    expect(cmp.drafts()[0].isDuplicate).toBe(true);
    expect(cmp.drafts()[1].guests.length).toBe(2);

    // Template download
    cmp.downloadTemplate('csv');
    const tplReq = httpMock.expectOne((r) => r.url.includes('/import/template') && r.params.get('format') === 'csv');
    expect(tplReq.request.method).toBe('GET');
    tplReq.flush(new Blob(['a,b'], { type: 'text/csv' }));

    httpMock.verify();
  });
});
