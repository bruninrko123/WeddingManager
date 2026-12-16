import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { SupplierService } from './supplier';
import { SupplierCategory, SupplierStatus } from '../models/supplier';
import { environment } from '../../../../environments/environment';

describe('SupplierService', () => {
  let service: SupplierService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(SupplierService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('creates a supplier with a selected category', () => {
    const weddingId = 'w-1';
    service
      .createSupplier(weddingId, {
        name: 'Atelier Flora',
        email: 'hello@flora.test',
        phoneNumber: '',
        description: 'Bouquets and table garlands',
        status: SupplierStatus.Quoted,
        category: SupplierCategory.FloralsAndDecor,
      })
      .subscribe((supplier) => {
        expect(supplier.category).toBe(SupplierCategory.FloralsAndDecor);
        expect(supplier.status).toBe(SupplierStatus.Quoted);
      });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/suppliers/CreateSupplier`,
    );
    expect(req.request.method).toBe('POST');
    expect(req.request.body.category).toBe(SupplierCategory.FloralsAndDecor);
    req.flush({
      id: 's-1',
      weddingId,
      name: 'Atelier Flora',
      email: 'hello@flora.test',
      phoneNumber: '',
      description: 'Bouquets and table garlands',
      status: SupplierStatus.Quoted,
      category: SupplierCategory.FloralsAndDecor,
      createdAt: '2026-01-01T00:00:00Z',
      isArchived: false,
      archivedAt: null,
      documents: [],
    });
  });

  it('updates supplier category and status', () => {
    const weddingId = 'w-1';
    const supplierId = 's-1';
    service
      .updateSupplier(weddingId, supplierId, {
        name: 'Atelier Flora',
        email: 'hello@flora.test',
        phoneNumber: '',
        description: '',
        status: SupplierStatus.Booked,
        category: SupplierCategory.Other,
      })
      .subscribe((updated) => {
        expect(updated.status).toBe(SupplierStatus.Booked);
        expect(updated.category).toBe(SupplierCategory.Other);
      });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/suppliers/${supplierId}`,
    );
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.category).toBe(SupplierCategory.Other);
    req.flush({
      id: supplierId,
      weddingId,
      name: 'Atelier Flora',
      email: 'hello@flora.test',
      phoneNumber: '',
      description: '',
      status: SupplierStatus.Booked,
      category: SupplierCategory.Other,
      createdAt: '2026-01-01T00:00:00Z',
      isArchived: false,
      archivedAt: null,
      documents: [],
    });
  });
});
