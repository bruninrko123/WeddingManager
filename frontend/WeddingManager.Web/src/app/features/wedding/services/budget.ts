import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../environments/environment';
import { BudgetSummary, Expense, SaveExpensePayload } from '../models/budget';

/**
 * HTTP client for wedding budget, expenses, and installment schedule endpoints.
 */
@Injectable({
  providedIn: 'root',
})
export class BudgetService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  getBudgetSummary(weddingId: string): Observable<BudgetSummary> {
    return this.http.get<BudgetSummary>(`${this.apiUrl}/api/weddings/${weddingId}/budget`);
  }

  updatePlannedBudget(weddingId: string, plannedBudget: number | null): Observable<BudgetSummary> {
    return this.http.put<BudgetSummary>(`${this.apiUrl}/api/weddings/${weddingId}/budget`, {
      plannedBudget,
    });
  }

  createExpense(weddingId: string, payload: SaveExpensePayload): Observable<Expense> {
    return this.http.post<Expense>(`${this.apiUrl}/api/weddings/${weddingId}/expenses`, payload);
  }

  updateExpense(
    weddingId: string,
    expenseId: string,
    payload: SaveExpensePayload,
  ): Observable<Expense> {
    return this.http.put<Expense>(
      `${this.apiUrl}/api/weddings/${weddingId}/expenses/${expenseId}`,
      payload,
    );
  }

  deleteExpense(weddingId: string, expenseId: string): Observable<void> {
    return this.http.delete<void>(
      `${this.apiUrl}/api/weddings/${weddingId}/expenses/${expenseId}`,
    );
  }

  toggleInstallment(
    weddingId: string,
    expenseId: string,
    installmentId: string,
    isPaid?: boolean,
  ): Observable<Expense> {
    return this.http.patch<Expense>(
      `${this.apiUrl}/api/weddings/${weddingId}/expenses/${expenseId}/installments/${installmentId}/toggle`,
      isPaid === undefined ? {} : { isPaid },
    );
  }
}
