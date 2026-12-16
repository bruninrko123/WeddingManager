import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { BudgetService } from './budget';
import { ExpenseStatus, ExpenseType, splitExpenseAmount } from '../models/budget';
import { environment } from '../../../../environments/environment';

describe('BudgetService & splitExpenseAmount', () => {
  let service: BudgetService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(BudgetService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('splits uneven amounts with rounding remainder on the final installment and monthly dates', () => {
    const rows = splitExpenseAmount(100, 3, '2026-01-31');
    expect(rows.length).toBe(3);
    expect(rows.map((r) => r.amount)).toEqual([33.33, 33.33, 33.34]);
    expect(rows.map((r) => r.dueDate)).toEqual(['2026-01-31', '2026-02-28', '2026-03-31']);
    expect(rows.every((r) => r.isPaid === false)).toBe(true);
  });

  it('loads budget summary and updates planned budget', () => {
    const weddingId = 'w-1';
    service.getBudgetSummary(weddingId).subscribe((summary) => {
      expect(summary.plannedBudget).toBe(20000);
      expect(summary.totalCommitted).toBe(5000);
    });

    const getReq = httpMock.expectOne(`${environment.apiUrl}/api/weddings/${weddingId}/budget`);
    expect(getReq.request.method).toBe('GET');
    getReq.flush({
      plannedBudget: 20000,
      totalCommitted: 5000,
      totalPaid: 1000,
      totalRemainingToPay: 4000,
      remainingBudget: 15000,
      percentageUsed: 25,
      overdueInstallmentCount: 0,
      expenses: [],
      upcomingInstallments: [],
    });

    service.updatePlannedBudget(weddingId, 25000).subscribe((updated) => {
      expect(updated.plannedBudget).toBe(25000);
    });

    const putReq = httpMock.expectOne(`${environment.apiUrl}/api/weddings/${weddingId}/budget`);
    expect(putReq.request.method).toBe('PUT');
    expect(putReq.request.body).toEqual({ plannedBudget: 25000 });
    putReq.flush({
      plannedBudget: 25000,
      totalCommitted: 5000,
      totalPaid: 1000,
      totalRemainingToPay: 4000,
      remainingBudget: 20000,
      percentageUsed: 20,
      overdueInstallmentCount: 0,
      expenses: [],
      upcomingInstallments: [],
    });
  });

  it('toggles an installment paid state via PATCH and receives recalculated expense status', () => {
    const weddingId = 'w-1';
    service.toggleInstallment(weddingId, 'exp-1', 'inst-1', true).subscribe((expense) => {
      expect(expense.status).toBe(ExpenseStatus.PartiallyPaid);
      expect(expense.paidAmount).toBe(500);
    });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/expenses/exp-1/installments/inst-1/toggle`,
    );
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isPaid: true });
    req.flush({
      id: 'exp-1',
      weddingId,
      supplierId: null,
      supplierName: null,
      title: 'Venue',
      category: ExpenseType.Venue,
      totalAmount: 1500,
      paidAmount: 500,
      status: ExpenseStatus.PartiallyPaid,
      dueDate: '2026-05-01',
      paidDate: null,
      notes: null,
      createdAt: '2026-01-01T00:00:00Z',
      installments: [],
    });
  });
});
