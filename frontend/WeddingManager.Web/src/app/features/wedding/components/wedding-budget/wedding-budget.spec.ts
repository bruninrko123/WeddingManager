import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { SupplierService } from '../../../suppliers/services/supplier';
import { BudgetSummary, Expense, ExpenseStatus, ExpenseType } from '../../models/budget';
import { BudgetService } from '../../services/budget';
import { WeddingContextService } from '../../services/wedding-context.service';
import { WeddingBudgetComponent } from './wedding-budget';

describe('WeddingBudgetComponent', () => {
  let component: WeddingBudgetComponent;
  let budgetServiceMock: {
    getBudgetSummary: ReturnType<typeof vi.fn>;
    updatePlannedBudget: ReturnType<typeof vi.fn>;
    createExpense: ReturnType<typeof vi.fn>;
    updateExpense: ReturnType<typeof vi.fn>;
    deleteExpense: ReturnType<typeof vi.fn>;
    toggleInstallment: ReturnType<typeof vi.fn>;
  };

  const emptySummary: BudgetSummary = {
    plannedBudget: 10000,
    totalCommitted: 0,
    totalPaid: 0,
    totalRemainingToPay: 0,
    remainingBudget: 10000,
    percentageUsed: 0,
    overdueInstallmentCount: 0,
    expenses: [],
    upcomingInstallments: [],
  };

  beforeEach(async () => {
    budgetServiceMock = {
      getBudgetSummary: vi.fn().mockReturnValue(of(emptySummary)),
      updatePlannedBudget: vi.fn().mockReturnValue(of(emptySummary)),
      createExpense: vi.fn().mockReturnValue(of({} as Expense)),
      updateExpense: vi.fn().mockReturnValue(of({} as Expense)),
      deleteExpense: vi.fn().mockReturnValue(of(void 0)),
      toggleInstallment: vi.fn().mockReturnValue(of({} as Expense)),
    };

    const supplierServiceMock = {
      getSuppliers: vi.fn().mockReturnValue(of([])),
    };

    const weddingContextMock = {
      activeWeddingId: signal<string | null>('wedding-1'),
    };

    await TestBed.configureTestingModule({
      imports: [WeddingBudgetComponent],
      providers: [
        { provide: BudgetService, useValue: budgetServiceMock },
        { provide: SupplierService, useValue: supplierServiceMock },
        { provide: WeddingContextService, useValue: weddingContextMock },
      ],
    }).compileComponents();

    const fixture = TestBed.createComponent(WeddingBudgetComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('automatically updates installment rows when installment count changes on a new expense', () => {
    component.openAddExpenseModal();
    component.formTitle = 'Catering';
    component.formTotalAmount = '1000';
    component.firstInstallmentDate = '2027-01-15';
    component.setPaymentMode('installments');

    expect(component.installmentRows.length).toBe(3);

    component.onAutoSplitCountChange(5);

    expect(component.installmentRows.length).toBe(5);
    expect(component.installmentRows.map((r) => r.amount)).toEqual([200, 200, 200, 200, 200]);
    expect(component.installmentSum).toBe(1000);
    expect(component.installmentDifference).toBe(0);
    expect(component.modalError()).toBe('');
  });

  it('regenerates installments and submits the updated count when editing an existing expense', () => {
    const existingExpense: Expense = {
      id: 'exp-1',
      weddingId: 'wedding-1',
      supplierId: null,
      supplierName: null,
      title: 'Venue Rental',
      category: ExpenseType.Venue,
      totalAmount: 3000,
      paidAmount: 0,
      status: ExpenseStatus.Pending,
      dueDate: '2027-02-01',
      paidDate: null,
      notes: null,
      createdAt: '2026-12-01T00:00:00Z',
      installments: [
        {
          id: 'inst-1',
          expenseId: 'exp-1',
          installmentNumber: 1,
          amount: 1000,
          dueDate: '2027-02-01',
          isPaid: false,
          paidDate: null,
          isOverdue: false,
          notes: null,
        },
        {
          id: 'inst-2',
          expenseId: 'exp-1',
          installmentNumber: 2,
          amount: 1000,
          dueDate: '2027-03-01',
          isPaid: false,
          paidDate: null,
          isOverdue: false,
          notes: null,
        },
        {
          id: 'inst-3',
          expenseId: 'exp-1',
          installmentNumber: 3,
          amount: 1000,
          dueDate: '2027-04-01',
          isPaid: false,
          paidDate: null,
          isOverdue: false,
          notes: null,
        },
      ],
    };

    component.openEditExpenseModal(existingExpense);
    expect(component.installmentRows.length).toBe(3);

    component.onAutoSplitCountChange(5);
    expect(component.installmentRows.length).toBe(5);
    expect(component.installmentSum).toBe(3000);

    component.saveExpense();

    expect(budgetServiceMock.updateExpense).toHaveBeenCalledTimes(1);
    const [, expenseId, payload] = budgetServiceMock.updateExpense.mock.calls[0];
    expect(expenseId).toBe('exp-1');
    expect(payload.installments).toHaveLength(5);
    const sentSum = payload.installments.reduce(
      (sum: number, item: { amount: number }) => sum + item.amount,
      0,
    );
    expect(sentSum).toBe(3000);
  });

  it('populates split amounts after switching to installments first and shifts due dates when first date changes', () => {
    component.openAddExpenseModal();
    component.formTitle = 'Photography';
    component.firstInstallmentDate = '2027-03-10';
    component.setPaymentMode('installments');

    expect(component.installmentRows.length).toBe(3);
    expect(component.installmentRows.every((r) => r.amount === 0)).toBe(true);
    expect(component.modalError()).toBe('');

    component.onTotalAmountChange('900');
    expect(component.installmentRows.map((r) => r.amount)).toEqual([300, 300, 300]);

    component.onFirstInstallmentDateChange('2027-05-31');
    expect(component.installmentRows.map((r) => r.amount)).toEqual([300, 300, 300]);
    expect(component.installmentRows.map((r) => r.dueDate)).toEqual([
      '2027-05-31',
      '2027-06-30',
      '2027-07-31',
    ]);
  });

  it('blocks saveExpense and sets modalError for invalid installment counts without submitting stale rows', () => {
    component.openAddExpenseModal();
    component.formTitle = 'Florals';
    component.formTotalAmount = '600';
    component.setPaymentMode('installments');
    expect(component.installmentRows.length).toBe(3);

    for (const invalidValue of [0, 50, '']) {
      component.onAutoSplitCountChange(invalidValue);
      component.saveExpense();
      expect(component.modalError()).toBe('Enter between 1 and 48 installments.');
      expect(budgetServiceMock.createExpense).not.toHaveBeenCalled();
    }
  });

  it('saves planned budget safely when Angular NumberValueAccessor writes a JS number, null, or string', () => {
    component.startEditPlannedBudget();
    component.plannedBudgetInput = 25000;
    component.savePlannedBudget();
    expect(budgetServiceMock.updatePlannedBudget).toHaveBeenCalledWith('wedding-1', 25000);

    component.startEditPlannedBudget();
    component.plannedBudgetInput = 25000.5;
    component.savePlannedBudget();
    expect(budgetServiceMock.updatePlannedBudget).toHaveBeenCalledWith('wedding-1', 25000.5);

    component.startEditPlannedBudget();
    component.plannedBudgetInput = null;
    component.savePlannedBudget();
    expect(budgetServiceMock.updatePlannedBudget).toHaveBeenCalledWith('wedding-1', null);

    component.startEditPlannedBudget();
    component.plannedBudgetInput = '';
    component.savePlannedBudget();
    expect(budgetServiceMock.updatePlannedBudget).toHaveBeenCalledWith('wedding-1', null);
  });

  it('rejects negative planned budget numbers without calling updatePlannedBudget', () => {
    component.startEditPlannedBudget();
    component.plannedBudgetInput = -5;
    component.savePlannedBudget();

    expect(budgetServiceMock.updatePlannedBudget).not.toHaveBeenCalled();
    expect(component.errorMessage()).toBe('Enter a valid non-negative planned budget.');
  });

  it('handles numeric values passed to onTotalAmountChange from <input type="number">', () => {
    component.openAddExpenseModal();
    component.formTitle = 'Band';
    component.setPaymentMode('installments');

    component.onTotalAmountChange(1500);
    expect(component.installmentRows.map((r) => r.amount)).toEqual([500, 500, 500]);

    component.saveExpense();
    expect(budgetServiceMock.createExpense).toHaveBeenCalledTimes(1);
    const [, payload] = budgetServiceMock.createExpense.mock.calls[0];
    expect(payload.totalAmount).toBe(1500);
  });

  it('saves planned budget through real DOM <input type="number"> NumberValueAccessor binding', async () => {
    const fixture = TestBed.createComponent(WeddingBudgetComponent);
    fixture.detectChanges();

    const setBtn = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>).find(
      (b) => b.textContent?.trim() === 'Edit' || b.textContent?.trim() === 'Set target',
    );
    expect(setBtn).toBeTruthy();
    setBtn!.click();
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('.planned-edit input[type="number"]') as HTMLInputElement;
    expect(input).toBeTruthy();
    input.value = '25000';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();

    const saveBtn = fixture.nativeElement.querySelector('.planned-edit button.button-primary') as HTMLButtonElement;
    expect(saveBtn).toBeTruthy();
    saveBtn.click();
    fixture.detectChanges();

    expect(budgetServiceMock.updatePlannedBudget).toHaveBeenCalledWith('wedding-1', 25000);
  });
});
