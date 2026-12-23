import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MessageTemplateEditorComponent } from './message-template-editor';

describe('MessageTemplateEditorComponent', () => {
  it('hydrates visual pill tokens with zero raw {{}} syntax and saves templates', () => {
    TestBed.configureTestingModule({
      imports: [MessageTemplateEditorComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    const fixture = TestBed.createComponent(MessageTemplateEditorComponent);
    const comp = fixture.componentInstance;
    const httpMock = TestBed.inject(HttpTestingController);

    comp.weddingId = 'w1';
    comp.wedding = { name: 'Ana & Pedro', weddingDate: '2027-10-17', location: 'Villa' };
    comp.settings = {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '55',
      defaultLanguage: 'en',
      effectiveInviteTemplate: 'Hi {{contact_name}}! Link: {{confirm_link}}',
      effectiveReminderTemplate: 'Reminder {{contact_name}}!',
    };
    comp.customFields = [];
    comp.groups = [];
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    expect(el.textContent).not.toContain('{{');
    expect(el.textContent?.toLowerCase()).not.toContain('rsvp');
    expect(el.querySelectorAll('[data-token]').length).toBe(2);

    // Insert a built-in token from toolbar
    comp.insertTokenFromToolbar('venue', false);
    fixture.detectChanges();
    expect(el.querySelectorAll('[data-token]').length).toBe(3);

    // Save template
    comp.saveAll();
    const req = httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests/settings'));
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.inviteMessageTemplate).toContain('{{venue}}');
    req.flush(comp.settings);

    httpMock.verify();
  });

  it('creates a new custom detail and inserts its pill', () => {
    TestBed.configureTestingModule({
      imports: [MessageTemplateEditorComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });

    const fixture = TestBed.createComponent(MessageTemplateEditorComponent);
    const comp = fixture.componentInstance;
    const httpMock = TestBed.inject(HttpTestingController);

    comp.weddingId = 'w1';
    comp.wedding = { name: 'Ana & Pedro', weddingDate: '2027-10-17', location: 'Villa' };
    comp.settings = {
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      effectivePhoneCountryCode: '55',
      defaultLanguage: 'en',
      effectiveInviteTemplate: 'Hi {{contact_name}}!',
      effectiveReminderTemplate: 'Hi!',
    };
    fixture.detectChanges();

    comp.newCustomLabel.set('Dress color');
    comp.createCustomField();

    const req = httpMock.expectOne((r) => r.url.endsWith('/api/weddings/w1/guests/custom-fields'));
    expect(req.request.method).toBe('POST');
    req.flush({ id: 'cf1', key: 'dress_color', label: 'Dress color', displayOrder: 0 });
    fixture.detectChanges();

    expect(comp.customFields.length).toBe(1);
    expect(fixture.nativeElement.querySelectorAll('[data-token="dress_color"]').length).toBe(1);

    httpMock.verify();
  });
});
