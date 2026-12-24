import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { WeddingContextService } from '../../../wedding/services/wedding-context.service';
import {
  AgeGroup,
  AttendanceStatus,
  GuestWorkspaceResponse,
} from '../../models/guest-attendance.models';
import { WeddingGuestsComponent } from './wedding-guests';

function makeWorkspace(): GuestWorkspaceResponse {
  return {
    summary: {
      totalGroups: 1,
      sentGroups: 1,
      invitedCount: 2,
      confirmedCount: 1,
      pendingCount: 1,
      declinedCount: 0,
      confirmedAdults: 1,
      confirmedChildren: 0,
      confirmedInfants: 0,
      dietaryNotesCount: 1,
    },
    groups: [
      {
        id: 'g1',
        weddingId: 'w1',
        name: 'Oliveira Family',
        contactName: 'Maria',
        phone: '11999990000',
        side: 'Bride',
        confirmCode: 'code-1',
        inviteSentAt: '2026-12-01T12:00:00Z',
        customValues: {},
        createdAt: '2026-12-01T10:00:00Z',
        guests: [
          {
            id: 'p1',
            fullName: 'Maria Oliveira',
            ageGroup: AgeGroup.Adult,
            attendanceStatus: AttendanceStatus.Confirmed,
            dietaryNotes: 'Gluten-free',
            isPlusOne: false,
            displayOrder: 0,
          },
          {
            id: 'p2',
            fullName: 'Carlos Oliveira',
            ageGroup: AgeGroup.Adult,
            attendanceStatus: AttendanceStatus.Pending,
            isPlusOne: false,
            displayOrder: 1,
          },
        ],
      },
    ],
    customFields: [],
    settings: {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '55',
      defaultLanguage: 'en',
      effectiveInviteTemplate: 'Hi {{contact_name}}! {{confirm_link}}',
      effectiveReminderTemplate: 'Reminder {{contact_name}}! {{confirm_link}}',
    },
  };
}

describe('WeddingGuestsComponent', () => {
  function setup(role: WeddingRole) {
    const contextStub = {
      activeWeddingId: signal('w1'),
      currentUserRole: signal(role),
      activeWedding: signal({
        id: 'w1',
        name: 'Ana & Pedro',
        weddingDate: '2027-10-17',
        location: 'Itatiba',
        role,
      }),
    };

    TestBed.configureTestingModule({
      imports: [WeddingGuestsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: WeddingContextService, useValue: contextStub },
      ],
    });

    const fixture = TestBed.createComponent(WeddingGuestsComponent);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests')).flush(makeWorkspace());
    fixture.detectChanges();
    return { fixture, httpMock };
  }

  it('renders KPIs, allows owner mutations, and never displays RSVP acronym', () => {
    const { fixture, httpMock } = setup(WeddingRole.Owner);
    const el: HTMLElement = fixture.nativeElement;

    expect(el.textContent).toContain('Guests & Attendance');
    expect(el.textContent).toContain('Oliveira Family');
    expect(el.textContent).toContain('+ Add group');
    expect(el.textContent?.toLowerCase()).not.toContain('rsvp');
    expect(el.textContent).not.toContain('{{');

    fixture.componentInstance.toggleGroupExpand('g1');
    fixture.detectChanges();

    const group = fixture.componentInstance.groups()[0];
    fixture.componentInstance.setGuestStatus(group, group.guests[1], AttendanceStatus.Confirmed);
    const patch = httpMock.expectOne((r) => r.url.endsWith('/groups/g1/guests/p2/status'));
    expect(patch.request.method).toBe('PATCH');
    patch.flush(group);

    httpMock.verify();
  });

  it('gates mutations in read-only mode for Member role while keeping Export available', () => {
    const { fixture, httpMock } = setup(WeddingRole.Member);
    const el: HTMLElement = fixture.nativeElement;

    expect(el.textContent).toContain('read-only');
    expect(el.textContent).not.toContain('+ Add group');
    expect(el.textContent).not.toContain('Send on WhatsApp');
    expect(el.textContent).not.toContain('Import');
    expect(el.textContent).toContain('Export');

    httpMock.verify();
  });

  it('closes filter popover and export menu on outside click and mutually excludes them', () => {
    const { fixture, httpMock } = setup(WeddingRole.Owner);
    const comp = fixture.componentInstance;

    comp.toggleFilterPopover();
    expect(comp.showFilterPopover()).toBe(true);
    expect(comp.showExportMenu()).toBe(false);

    comp.toggleExportMenu();
    expect(comp.showFilterPopover()).toBe(false);
    expect(comp.showExportMenu()).toBe(true);

    document.body.click();
    fixture.detectChanges();
    expect(comp.showExportMenu()).toBe(false);
    expect(comp.showFilterPopover()).toBe(false);

    httpMock.verify();
  });

  it('reloads guest workspace when activeWeddingId changes', () => {
    const activeWeddingId = signal('w1');
    const contextStub = {
      activeWeddingId,
      currentUserRole: signal(WeddingRole.Owner),
      activeWedding: signal({
        id: 'w1',
        name: 'Ana & Pedro',
        weddingDate: '2027-10-17',
        location: 'Itatiba',
        role: WeddingRole.Owner,
      }),
    };

    TestBed.configureTestingModule({
      imports: [WeddingGuestsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: WeddingContextService, useValue: contextStub },
      ],
    });

    const fixture = TestBed.createComponent(WeddingGuestsComponent);
    const httpMock = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests')).flush(makeWorkspace());
    fixture.detectChanges();

    activeWeddingId.set('w2');
    fixture.detectChanges();
    const w2Workspace = makeWorkspace();
    w2Workspace.groups = [];
    w2Workspace.summary.totalGroups = 0;
    httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w2/guests')).flush(w2Workspace);
    fixture.detectChanges();

    expect(fixture.componentInstance.groups().length).toBe(0);
    httpMock.verify();
  });
});
