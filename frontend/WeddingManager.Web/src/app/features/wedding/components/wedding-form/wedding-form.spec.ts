import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { environment } from '../../../../../environments/environment';
import { WeddingRole } from '../../../../core/auth/auth.models';
import { I18nService } from '../../../../core/i18n/i18n.service';
import { Wedding } from '../../models/wedding';
import { WeddingForm } from './wedding-form';

describe('WeddingForm', () => {
  let component: WeddingForm;
  let fixture: ComponentFixture<WeddingForm>;
  let httpMock: HttpTestingController;
  let i18n: I18nService;

  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [WeddingForm],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    i18n = TestBed.inject(I18nService);
    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(WeddingForm);
    component = fixture.componentInstance;
    await fixture.whenStable();
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });

  it('initializes defaultLanguage to active UI language on create and submits it', async () => {
    await i18n.setLanguage('pt-BR', { persistToAccount: false });
    component.wedding = null;
    component.ngOnChanges();

    expect(component.weddingForm.controls.defaultLanguage.value).toBe('pt-BR');

    component.weddingForm.setValue({
      name: 'Clara & Lucas',
      weddingDate: '2027-07-10',
      location: 'São Paulo',
      defaultLanguage: 'es',
    });

    let emittedId = '';
    component.saved.subscribe((id) => (emittedId = id));
    component.onSubmit();

    const req = httpMock.expectOne(`${environment.apiUrl}/api/Wedding/CreateWedding`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      name: 'Clara & Lucas',
      weddingDate: '2027-07-10',
      location: 'São Paulo',
      defaultLanguage: 'es',
    });
    req.flush({ id: 'w-new' });
    expect(emittedId).toBe('w-new');
  });

  it('resets defaultLanguage from wedding on edit and submits updates', () => {
    const existing: Wedding = {
      id: 'w-1',
      name: 'Villa Celebration',
      weddingDate: '2027-05-15',
      location: 'Lisbon',
      defaultLanguage: 'pt-BR',
      currentUserRole: WeddingRole.Owner,
    };

    component.wedding = existing;
    component.ngOnChanges();
    expect(component.weddingForm.controls.defaultLanguage.value).toBe('pt-BR');

    component.weddingForm.controls.defaultLanguage.setValue('en');
    component.onSubmit();

    const req = httpMock.expectOne(`${environment.apiUrl}/api/Wedding/UpdateWedding/w-1`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.defaultLanguage).toBe('en');
    req.flush({});
  });
});
