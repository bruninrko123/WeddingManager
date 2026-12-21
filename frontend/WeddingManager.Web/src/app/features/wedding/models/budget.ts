/** Payment status; numeric values match backend `ExpenseStatus`. */
export enum ExpenseStatus {
  Pending = 1,
  PartiallyPaid = 2,
  Paid = 3,
  Overdue = 4,
  Cancelled = 5,
}

/** Spending category; numeric values match backend `ExpenseType`. */
export enum ExpenseType {
  Venue = 1,
  Decoration = 2,
  Food = 3,
  Photography = 4,
  Service = 5,
  Other = 6,
}

export const EXPENSE_STATUS_LABELS: Record<ExpenseStatus, string> = {
  [ExpenseStatus.Pending]: 'Pending',
  [ExpenseStatus.PartiallyPaid]: 'Partially Paid',
  [ExpenseStatus.Paid]: 'Paid',
  [ExpenseStatus.Overdue]: 'Overdue',
  [ExpenseStatus.Cancelled]: 'Cancelled',
};

export const EXPENSE_TYPE_LABELS: Record<ExpenseType, string> = {
  [ExpenseType.Venue]: 'Venue',
  [ExpenseType.Decoration]: 'Decoration & Florals',
  [ExpenseType.Food]: 'Food & Beverage',
  [ExpenseType.Photography]: 'Photography & Video',
  [ExpenseType.Service]: 'Services & Entertainment',
  [ExpenseType.Other]: 'Other',
};

export interface ExpenseInstallmentInput {
  amount: number;
  dueDate: string;
  isPaid: boolean;
  paidDate: string | null;
  notes: string | null;
}

export interface ExpenseInstallment {
  id: string;
  expenseId: string;
  installmentNumber: number;
  amount: number;
  dueDate: string;
  isPaid: boolean;
  paidDate: string | null;
  isOverdue: boolean;
  notes: string | null;
}

export interface Expense {
  id: string;
  weddingId: string;
  supplierId: string | null;
  supplierName: string | null;
  title: string;
  category: ExpenseType;
  totalAmount: number;
  paidAmount: number;
  status: ExpenseStatus;
  dueDate: string | null;
  paidDate: string | null;
  notes: string | null;
  createdAt: string;
  installments: ExpenseInstallment[];
}

export interface SaveExpensePayload {
  title: string;
  category: ExpenseType;
  totalAmount: number;
  supplierId: string | null;
  status: ExpenseStatus;
  dueDate: string | null;
  paidDate: string | null;
  notes: string | null;
  autoSplitCount: number | null;
  firstInstallmentDueDate: string | null;
  installments: ExpenseInstallmentInput[] | null;
}

export interface UpcomingInstallment {
  id: string;
  expenseId: string;
  expenseTitle: string;
  category: ExpenseType;
  supplierName: string | null;
  installmentNumber: number;
  totalInstallments: number;
  amount: number;
  dueDate: string;
  isOverdue: boolean;
}

export interface BudgetSummary {
  plannedBudget: number | null;
  totalCommitted: number;
  totalPaid: number;
  totalRemainingToPay: number;
  remainingBudget: number | null;
  percentageUsed: number;
  overdueInstallmentCount: number;
  expenses: Expense[];
  upcomingInstallments: UpcomingInstallment[];
}

/**
 * Splits `total` into `count` monthly installments starting on `firstDueDate`,
 * putting any rounding cent remainder on the final installment.
 */
export function splitExpenseAmount(
  total: number,
  count: number,
  firstDueDate: string,
): ExpenseInstallmentInput[] {
  const safeCount = Math.max(1, Math.min(48, Math.floor(count)));
  const totalCents = Math.round(total * 100);
  const baseCents = Math.floor(totalCents / safeCount);
  const remainderCents = totalCents - baseCents * safeCount;

  const [y, m, d] = (firstDueDate || new Date().toISOString().slice(0, 10))
    .split('-')
    .map(Number);

  return Array.from({ length: safeCount }, (_, index) => {
    const cents = index === safeCount - 1 ? baseCents + remainderCents : baseCents;
    const due = addMonthsClamped(y, m - 1, d, index);
    return {
      amount: Number((cents / 100).toFixed(2)),
      dueDate: due,
      isPaid: false,
      paidDate: null,
      notes: null,
    };
  });
}

/**
 * Shifts each installment's due date monthly starting at `firstDueDate`,
 * preserving amounts, payment status, paid dates, and notes.
 */
export function recalculateInstallmentDates(
  rows: ExpenseInstallmentInput[],
  firstDueDate: string,
): ExpenseInstallmentInput[] {
  const [y, m, d] = (firstDueDate || new Date().toISOString().slice(0, 10))
    .split('-')
    .map(Number);

  return rows.map((row, index) => ({
    ...row,
    dueDate: addMonthsClamped(y, m - 1, d, index),
  }));
}

function addMonthsClamped(year: number, monthIndex: number, day: number, monthsToAdd: number): string {
  const targetMonthTotal = monthIndex + monthsToAdd;
  const targetYear = year + Math.floor(targetMonthTotal / 12);
  const targetMonth = ((targetMonthTotal % 12) + 12) % 12;
  const lastDayOfMonth = new Date(Date.UTC(targetYear, targetMonth + 1, 0)).getUTCDate();
  const clampedDay = Math.min(day, lastDayOfMonth);
  const mm = String(targetMonth + 1).padStart(2, '0');
  const dd = String(clampedDay).padStart(2, '0');
  return `${targetYear}-${mm}-${dd}`;
}
