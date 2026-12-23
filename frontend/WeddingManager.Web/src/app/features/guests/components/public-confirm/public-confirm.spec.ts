import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { I18nService } from '../../../../core/i18n/i18n.service';
import {
  AgeGroup,
  AttendanceStatus,
  PublicConfirmResponse,
} from '../../models/guest-attendance.models';
import { PublicConfirmComponent } from './public-confirm';

describe('PublicConfirmComponent', () => {
  function setup(code = 'valid-code') {
    TestBed.configureTestingModule({
      imports: [PublicConfirmComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { paramMap: convertToParamMap({ code }) },
          },
        },
      ],
    });

    const fixture = TestBed.createComponent(PublicConfirmComponent);
    const httpMock = TestBed.inject(HttpTestingController);
    const i18n = TestBed.inject(I18nService);
    const applyLangSpy = vi.spyOn(i18n, 'applyDefaultLanguageIfGuestUnset').mockResolvedValue();
    fixture.detectChanges();
    return { fixture, httpMock, applyLangSpy };
  }

  it('supports partial save, reveals +1 name input, and applies default language', () => {
    const { fixture, httpMock, applyLangSpy } = setup('my-code');
    const response: PublicConfirmResponse = {
      weddingName: 'Ana & Pedro',
      weddingDate: '2027-10-17',
      location: 'Itatiba',
      defaultLanguage: 'pt-BR',
      confirmEnabled: true,
      allowEditsBeforeDeadline: true,
      canEdit: true,
      groupName: 'Rafael +1',
      contactName: 'Rafael',
      guests: [
        { id: 'p1', fullName: 'Rafael', ageGroup: AgeGroup.Adult, attendanceStatus: AttendanceStatus.Pending, isPlusOne: false },
        { id: 'p2', fullName: '', ageGroup: AgeGroup.Adult, attendanceStatus: AttendanceStatus.Pending, isPlusOne: true },
      ],
    };

    httpMock.expectOne((r) => r.url.endsWith('/api/confirm/my-code')).flush(response);
    fixture.detectChanges();

    expect(applyLangSpy).toHaveBeenCalledWith('pt-BR');
    expect(fixture.nativeElement.textContent?.toLowerCase()).not.toContain('rsvp');

    // Confirm only +1 -> name input appears
    fixture.componentInstance.toggleGuestStatus('p2', AttendanceStatus.Confirmed);
    fixture.detectChanges();
    const inputs = fixture.nativeElement.querySelectorAll('input[type="text"]');
    expect(inputs.length).toBeGreaterThan(0);

    fixture.componentInstance.updateGuestName('p2', 'Clara Mendes');
    fixture.componentInstance.saveResponse();

    const post = httpMock.expectOne((r) => r.url.endsWith('/api/confirm/my-code'));
    expect(post.request.method).toBe('POST');
    expect(post.request.body.guests[0].attendanceStatus).toBe(AttendanceStatus.Pending);
    expect(post.request.body.guests[1].fullName).toBe('Clara Mendes');
    post.flush({ ...response, lastRespondedAt: '2026-12-22T19:00:00Z' });
    fixture.detectChanges();

    expect(fixture.componentInstance.viewState()).toBe('receipt');
    httpMock.verify();
  });

  it('shows read-only state when confirmations are closed', () => {
    const { fixture, httpMock } = setup('closed-code');
    httpMock.expectOne((r) => r.url.endsWith('/api/confirm/closed-code')).flush({
      weddingName: 'Ana & Pedro',
      weddingDate: '2027-10-17',
      location: 'Itatiba',
      defaultLanguage: 'en',
      confirmEnabled: false,
      allowEditsBeforeDeadline: true,
      canEdit: false,
      closedReason: 'disabled',
      groupName: 'Family',
      guests: [
        { id: 'p1', fullName: 'Maria', ageGroup: AgeGroup.Adult, attendanceStatus: AttendanceStatus.Confirmed, isPlusOne: false },
      ],
    });
    fixture.detectChanges();

    expect(fixture.componentInstance.viewState()).toBe('readonly');
    expect(fixture.nativeElement.textContent).toContain('Confirmations are closed');
    httpMock.verify();
  });

  it('shows invalid link screen on 404', () => {
    const { fixture, httpMock } = setup('missing-code');
    httpMock
      .expectOne((r) => r.url.endsWith('/api/confirm/missing-code'))
      .flush({ detail: 'Not found' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();

    expect(fixture.componentInstance.viewState()).toBe('invalid');
    expect(fixture.nativeElement.textContent).toContain('Link not found');
    httpMock.verify();
  });
});
