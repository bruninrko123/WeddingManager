import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  AgeGroup,
  AttendanceSettings,
  AttendanceStatus,
  GuestGroupResponse,
} from '../../models/guest-attendance.models';
import { SendInviteModalComponent } from './send-invite-modal';

describe('SendInviteModalComponent', () => {
  const sampleGroup: GuestGroupResponse = {
    id: 'g1',
    weddingId: 'w1',
    name: 'Família Silva',
    contactName: 'Richard',
    phone: '(11) 98765-4321',
    confirmCode: 'code-123',
    customValues: {},
    createdAt: '2026-12-01T10:00:00Z',
    guests: [
      {
        id: 'p1',
        fullName: 'Richard dos Santos Alves',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: AttendanceStatus.Pending,
        isPlusOne: false,
        displayOrder: 0,
      },
      {
        id: 'p2',
        fullName: 'Lanny',
        ageGroup: AgeGroup.Adult,
        attendanceStatus: AttendanceStatus.Pending,
        isPlusOne: false,
        displayOrder: 1,
      },
    ],
  };

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  async function setup(uiLang: 'en' | 'pt-BR' | 'es', settings: AttendanceSettings) {
    TestBed.configureTestingModule({
      imports: [SendInviteModalComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    const i18n = TestBed.inject(I18nService);
    await i18n.setLanguage(uiLang, { persistToAccount: false });

    const fixture = TestBed.createComponent(SendInviteModalComponent);
    const comp = fixture.componentInstance;
    const httpMock = TestBed.inject(HttpTestingController);
    comp.weddingId = 'w1';
    comp.wedding = { name: 'Ana & Pedro', weddingDate: '2027-10-17', location: 'Fazenda' };
    comp.group = sampleGroup;
    comp.settings = settings;
    comp.customFields = [{ id: 'cf1', key: 'mesa', label: 'Mesa', displayOrder: 0 }];
    fixture.detectChanges();
    return { fixture, comp, httpMock };
  }

  it('uses Portuguese conjunction "e" when a custom message is rendered in pt-BR UI on a default "en" wedding', async () => {
    const { comp, httpMock } = await setup('pt-BR', {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '55',
      defaultLanguage: 'en',
      inviteMessageTemplate: 'Os convidados são: {{guest_names}}.',
      effectiveInviteTemplate: 'Os convidados são: {{guest_names}}.',
      effectiveReminderTemplate: 'Lembrete: {{guest_names}}.',
    });

    expect(comp.rendered().plain).toBe('Os convidados são: Richard dos Santos Alves e Lanny.');
    expect(comp.rendered().plain).not.toContain(' and ');
    httpMock.verify();
  });

  it('uses wedding language conjunction when planner UI language differs on default template', async () => {
    const { comp, httpMock } = await setup('en', {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '34',
      defaultLanguage: 'es',
      inviteMessageTemplate: null,
      effectiveInviteTemplate: 'Invitados: {{guest_names}}.',
      effectiveReminderTemplate: 'Recordatorio: {{guest_names}}.',
    });

    expect(comp.rendered().plain).toBe('Invitados: Richard dos Santos Alves y Lanny.');
    httpMock.verify();
  });

  it('saves missing custom detail quick-fill and updates rendered preview', async () => {
    const { comp, httpMock } = await setup('en', {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '55',
      defaultLanguage: 'en',
      inviteMessageTemplate: 'Hi {{contact_name}}, table: {{custom:mesa}}',
      effectiveInviteTemplate: 'Hi {{contact_name}}, table: {{custom:mesa}}',
      effectiveReminderTemplate: 'Reminder',
    });

    expect(comp.rendered().missingCustomFields.map((f) => f.key)).toEqual(['mesa']);
    comp.updateQuickFill('mesa', 'Mesa 4');
    comp.saveQuickFillDetails();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests/groups/g1'));
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.customValues).toEqual({ mesa: 'Mesa 4' });
    req.flush({ ...sampleGroup, customValues: { mesa: 'Mesa 4' } });

    expect(comp.rendered().missingCustomFields).toEqual([]);
    expect(comp.rendered().plain).toContain('Mesa 4');
    httpMock.verify();
  });
});
