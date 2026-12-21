import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  HostListener,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Supplier } from '../../../suppliers/models/supplier';
import { SupplierService } from '../../../suppliers/services/supplier';
import {
  BudgetSummary,
  EXPENSE_STATUS_LABELS,
  EXPENSE_TYPE_LABELS,
  Expense,
  ExpenseInstallmentInput,
  ExpenseStatus,
  ExpenseType,
  SaveExpensePayload,
  UpcomingInstallment,
  recalculateInstallmentDates,
  splitExpenseAmount,
} from '../../models/budget';
import { BudgetService } from '../../services/budget';
import { WeddingContextService } from '../../services/wedding-context.service';
import { extractApiErrorMessage } from '../../../../core/errors/api-error';

/**
 * Full Budget, Expenses & Installments workspace (`/weddings/:weddingId/budget`).
 */
@Component({
  selector: 'app-wedding-budget',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule],
  templateUrl: './wedding-budget.html',
  styleUrl: './wedding-budget.css',
})
export class WeddingBudgetComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly budgetService = inject(BudgetService);
  private readonly supplierService = inject(SupplierService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  readonly summary = signal<BudgetSummary | null>(null);
  readonly suppliers = signal<Supplier[]>([]);
  readonly isLoading = signal(false);
  readonly errorMessage = signal('');

  // Filters
  readonly searchQuery = signal('');
  readonly categoryFilter = signal<'all' | ExpenseType>('all');
  readonly statusFilter = signal<'all' | ExpenseStatus>('all');
  readonly expandedExpenseIds = signal<Record<string, boolean>>({});
  readonly confirmingDeleteId = signal<string | null>(null);

  // Planned budget inline editor
  readonly isEditingPlanned = signal(false);
  readonly isSavingPlanned = signal(false);
  plannedBudgetInput = '';

  // Expense composer modal
  readonly isModalOpen = signal(false);
  readonly editingExpenseId = signal<string | null>(null);
  readonly isSavingExpense = signal(false);
  readonly modalError = signal('');

  formTitle = '';
  formCategory: ExpenseType = ExpenseType.Other;
  formTotalAmount = '';
  formSupplierId = '';
  formStatus: ExpenseStatus = ExpenseStatus.Pending;
  formDueDate = '';
  formNotes = '';
  paymentMode: 'one-time' | 'installments' = 'one-time';
  autoSplitCount = 3;
  firstInstallmentDate = new Date().toISOString().slice(0, 10);
  installmentRows: ExpenseInstallmentInput[] = [];
  private hasCustomInstallmentEdits = false;

  readonly ExpenseStatus = ExpenseStatus;
  readonly ExpenseType = ExpenseType;

  readonly categoryOptions: { value: ExpenseType; label: string }[] = [
    { value: ExpenseType.Venue, label: EXPENSE_TYPE_LABELS[ExpenseType.Venue] },
    { value: ExpenseType.Decoration, label: EXPENSE_TYPE_LABELS[ExpenseType.Decoration] },
    { value: ExpenseType.Food, label: EXPENSE_TYPE_LABELS[ExpenseType.Food] },
    { value: ExpenseType.Photography, label: EXPENSE_TYPE_LABELS[ExpenseType.Photography] },
    { value: ExpenseType.Service, label: EXPENSE_TYPE_LABELS[ExpenseType.Service] },
    { value: ExpenseType.Other, label: EXPENSE_TYPE_LABELS[ExpenseType.Other] },
  ];

  readonly statusOptions: { value: ExpenseStatus; label: string }[] = [
    { value: ExpenseStatus.Pending, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Pending] },
    { value: ExpenseStatus.PartiallyPaid, label: EXPENSE_STATUS_LABELS[ExpenseStatus.PartiallyPaid] },
    { value: ExpenseStatus.Paid, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Paid] },
    { value: ExpenseStatus.Overdue, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Overdue] },
    { value: ExpenseStatus.Cancelled, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Cancelled] },
  ];

  readonly oneTimeStatusOptions: { value: ExpenseStatus; label: string }[] = [
    { value: ExpenseStatus.Pending, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Pending] },
    { value: ExpenseStatus.Paid, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Paid] },
    { value: ExpenseStatus.Overdue, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Overdue] },
    { value: ExpenseStatus.Cancelled, label: EXPENSE_STATUS_LABELS[ExpenseStatus.Cancelled] },
  ];

  readonly filteredExpenses = computed(() => {
    const list = this.summary()?.expenses ?? [];
    const query = this.searchQuery().trim().toLowerCase();
    const cat = this.categoryFilter();
    const status = this.statusFilter();

    return list.filter((expense) => {
      if (cat !== 'all' && expense.category !== cat) return false;
      if (status !== 'all' && expense.status !== status) return false;
      if (!query) return true;
      const haystack = [
        expense.title,
        expense.supplierName,
        expense.notes,
        this.getCategoryLabel(expense.category),
      ]
        .filter(Boolean)
        .join(' ')
        .toLowerCase();
      return haystack.includes(query);
    });
  });

  readonly donutDashArray = computed(() => {
    const circumference = 2 * Math.PI * 44;
    const pct = Math.min(100, Math.max(0, this.summary()?.percentageUsed ?? 0));
    const filled = (pct / 100) * circumference;
    return `${filled.toFixed(1)} ${circumference.toFixed(1)}`;
  });

  readonly donutToneClass = computed(() => {
    const pct = this.summary()?.percentageUsed ?? 0;
    if (pct > 100) return 'ring-danger';
    if (pct >= 85) return 'ring-amber';
    return 'ring-sage';
  });

  constructor() {
    effect(() => {
      const weddingId = this.weddingContext.activeWeddingId();
      if (!weddingId) {
        this.summary.set(null);
        this.suppliers.set([]);
        return;
      }
      this.loadBudget(weddingId);
      this.supplierService.getSuppliers(weddingId).subscribe({
        next: (list) => {
          this.suppliers.set(list);
          this.changeDetector.markForCheck();
        },
        error: () => {},
      });
    });
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isModalOpen()) {
      this.closeModal();
    }
  }

  getCategoryLabel(type: ExpenseType): string {
    return EXPENSE_TYPE_LABELS[type] ?? 'Other';
  }

  getStatusLabel(status: ExpenseStatus): string {
    return EXPENSE_STATUS_LABELS[status] ?? 'Pending';
  }

  getStatusClass(status: ExpenseStatus): string {
    switch (status) {
      case ExpenseStatus.Paid:
        return 'badge-paid';
      case ExpenseStatus.PartiallyPaid:
        return 'badge-partially-paid';
      case ExpenseStatus.Overdue:
        return 'badge-overdue';
      case ExpenseStatus.Cancelled:
        return 'badge-cancelled';
      default:
        return 'badge-pending';
    }
  }

  isDueSoon(item: UpcomingInstallment): boolean {
    if (item.isOverdue) return false;
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const due = new Date(`${item.dueDate}T00:00:00`);
    const days = Math.round((due.getTime() - today.getTime()) / (1000 * 60 * 60 * 24));
    return days >= 0 && days <= 7;
  }

  onCategoryFilterChange(val: string): void {
    this.categoryFilter.set(val === 'all' ? 'all' : (Number(val) as ExpenseType));
  }

  onStatusFilterChange(val: string): void {
    this.statusFilter.set(val === 'all' ? 'all' : (Number(val) as ExpenseStatus));
  }

  startEditPlannedBudget(): void {
    const current = this.summary()?.plannedBudget;
    this.plannedBudgetInput = current !== null && current !== undefined ? String(current) : '';
    this.isEditingPlanned.set(true);
  }

  savePlannedBudget(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || this.isSavingPlanned()) return;

    const raw = this.plannedBudgetInput.trim();
    const parsed = raw === '' ? null : Number(raw);
    if (parsed !== null && (Number.isNaN(parsed) || parsed < 0)) {
      this.errorMessage.set('Enter a valid non-negative planned budget.');
      return;
    }

    this.isSavingPlanned.set(true);
    this.errorMessage.set('');
    this.budgetService.updatePlannedBudget(weddingId, parsed).subscribe({
      next: (updated) => {
        this.summary.set(updated);
        this.isEditingPlanned.set(false);
        this.isSavingPlanned.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isSavingPlanned.set(false);
        this.errorMessage.set('Could not save planned budget.');
        this.changeDetector.markForCheck();
      },
    });
  }

  openAddExpenseModal(): void {
    this.editingExpenseId.set(null);
    this.formTitle = '';
    this.formCategory = ExpenseType.Other;
    this.formTotalAmount = '';
    this.formSupplierId = '';
    this.formStatus = ExpenseStatus.Pending;
    this.formDueDate = '';
    this.formNotes = '';
    this.paymentMode = 'one-time';
    this.autoSplitCount = 3;
    this.firstInstallmentDate = new Date().toISOString().slice(0, 10);
    this.installmentRows = [];
    this.hasCustomInstallmentEdits = false;
    this.modalError.set('');
    this.isModalOpen.set(true);
  }

  openEditExpenseModal(expense: Expense): void {
    this.editingExpenseId.set(expense.id);
    this.formTitle = expense.title;
    this.formCategory = expense.category;
    this.formTotalAmount = String(expense.totalAmount);
    this.formSupplierId = expense.supplierId ?? '';
    this.formStatus = expense.status;
    this.formDueDate = expense.dueDate ?? '';
    this.formNotes = expense.notes ?? '';
    this.modalError.set('');

    if (expense.installments.length > 0) {
      this.paymentMode = 'installments';
      this.autoSplitCount = expense.installments.length;
      this.firstInstallmentDate =
        expense.installments[0]?.dueDate ?? new Date().toISOString().slice(0, 10);
      this.installmentRows = expense.installments.map((inst) => ({
        amount: inst.amount,
        dueDate: inst.dueDate,
        isPaid: inst.isPaid,
        paidDate: inst.paidDate,
        notes: inst.notes,
      }));
      this.hasCustomInstallmentEdits = true;
    } else {
      this.paymentMode = 'one-time';
      this.installmentRows = [];
      this.hasCustomInstallmentEdits = false;
    }

    this.isModalOpen.set(true);
  }

  closeModal(): void {
    this.isModalOpen.set(false);
    this.modalError.set('');
  }

  setPaymentMode(mode: 'one-time' | 'installments'): void {
    this.paymentMode = mode;
    if (mode === 'installments' && this.installmentRows.length === 0) {
      const parsedTotal = Number(this.formTotalAmount);
      const safeTotal = !Number.isNaN(parsedTotal) && parsedTotal > 0 ? parsedTotal : 0;
      const requestedCount = Number(this.autoSplitCount);
      const safeCount =
        Number.isInteger(requestedCount) && requestedCount >= 1 && requestedCount <= 48
          ? requestedCount
          : 3;
      this.autoSplitCount = safeCount;
      this.installmentRows = splitExpenseAmount(
        safeTotal,
        safeCount,
        this.firstInstallmentDate || new Date().toISOString().slice(0, 10),
      );
      this.hasCustomInstallmentEdits = false;
      this.modalError.set('');
      this.changeDetector.markForCheck();
    }
  }

  onAutoSplitCountChange(value: number | string | null): void {
    this.autoSplitCount = value as number;
    if (value === '' || value === null) {
      return;
    }

    const count = Number(value);
    if (Number.isInteger(count) && count >= 1 && count <= 48) {
      const parsedTotal = Number(this.formTotalAmount);
      const safeTotal = !Number.isNaN(parsedTotal) && parsedTotal > 0 ? parsedTotal : 0;
      this.installmentRows = splitExpenseAmount(
        safeTotal,
        count,
        this.firstInstallmentDate || new Date().toISOString().slice(0, 10),
      );
      this.hasCustomInstallmentEdits = false;
      this.modalError.set('');
      this.changeDetector.markForCheck();
    }
  }

  onTotalAmountChange(value: string): void {
    this.formTotalAmount = value;
    if (this.paymentMode !== 'installments') {
      return;
    }

    const total = Number(value);
    if (Number.isNaN(total) || total <= 0) {
      return;
    }

    if (
      this.installmentRows.length === 0 ||
      !this.hasCustomInstallmentEdits ||
      this.installmentRows.every((r) => Number(r.amount) === 0)
    ) {
      const requestedCount = Number(this.autoSplitCount);
      const targetCount =
        Number.isInteger(requestedCount) && requestedCount >= 1 && requestedCount <= 48
          ? requestedCount
          : Math.max(1, this.installmentRows.length || 3);
      this.installmentRows = splitExpenseAmount(
        total,
        targetCount,
        this.firstInstallmentDate || new Date().toISOString().slice(0, 10),
      );
      this.changeDetector.markForCheck();
    }
  }

  onFirstInstallmentDateChange(value: string): void {
    this.firstInstallmentDate = value;
    if (
      this.paymentMode === 'installments' &&
      /^\d{4}-\d{2}-\d{2}$/.test(value) &&
      this.installmentRows.length > 0
    ) {
      this.installmentRows = recalculateInstallmentDates(this.installmentRows, value);
      this.changeDetector.markForCheck();
    }
  }

  markCustomInstallmentEdit(): void {
    this.hasCustomInstallmentEdits = true;
  }

  applyAutoSplit(): void {
    const count = Number(this.autoSplitCount);
    if (
      this.autoSplitCount === null ||
      (this.autoSplitCount as unknown) === '' ||
      !Number.isInteger(count) ||
      count < 1 ||
      count > 48
    ) {
      this.modalError.set('Enter between 1 and 48 installments.');
      return;
    }
    const total = Number(this.formTotalAmount);
    if (Number.isNaN(total) || total <= 0) {
      this.modalError.set('Enter a valid total amount before splitting into installments.');
      return;
    }
    this.modalError.set('');
    this.installmentRows = splitExpenseAmount(
      total,
      count,
      this.firstInstallmentDate || new Date().toISOString().slice(0, 10),
    );
    this.hasCustomInstallmentEdits = false;
    this.changeDetector.markForCheck();
  }

  get installmentSum(): number {
    return Number(
      this.installmentRows.reduce((acc, row) => acc + (Number(row.amount) || 0), 0).toFixed(2),
    );
  }

  get installmentDifference(): number {
    const total = Number(this.formTotalAmount) || 0;
    return Number((total - this.installmentSum).toFixed(2));
  }

  saveExpense(): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || this.isSavingExpense()) return;

    const title = this.formTitle.trim();
    const total = Number(this.formTotalAmount);
    if (!title) {
      this.modalError.set('Enter an expense title.');
      return;
    }
    if (Number.isNaN(total) || total <= 0) {
      this.modalError.set('Enter a valid amount greater than zero.');
      return;
    }

    let installments: ExpenseInstallmentInput[] | null = null;
    if (this.paymentMode === 'installments') {
      const requestedCount = Number(this.autoSplitCount);
      if (
        this.autoSplitCount === null ||
        (this.autoSplitCount as unknown) === '' ||
        !Number.isInteger(requestedCount) ||
        requestedCount < 1 ||
        requestedCount > 48
      ) {
        this.modalError.set('Enter between 1 and 48 installments.');
        return;
      }
      if (this.installmentRows.length === 0) {
        this.modalError.set('Generate or add at least one installment.');
        return;
      }
      if (Math.abs(this.installmentDifference) > 0.01) {
        this.modalError.set(
          'Installment amounts must equal the total amount (or click Auto-split to recalculate).',
        );
        return;
      }
      installments = this.installmentRows.map((row) => ({
        amount: Number(row.amount),
        dueDate: row.dueDate,
        isPaid: row.isPaid,
        paidDate: row.isPaid ? (row.paidDate || new Date().toISOString().slice(0, 10)) : null,
        notes: row.notes?.trim() || null,
      }));
    }

    const payload: SaveExpensePayload = {
      title,
      category: Number(this.formCategory) as ExpenseType,
      totalAmount: Number(total.toFixed(2)),
      supplierId: this.formSupplierId ? this.formSupplierId : null,
      status: Number(this.formStatus) as ExpenseStatus,
      dueDate: this.formDueDate ? this.formDueDate : null,
      paidDate:
        this.paymentMode === 'one-time' && Number(this.formStatus) === ExpenseStatus.Paid
          ? new Date().toISOString().slice(0, 10)
          : null,
      notes: this.formNotes.trim() || null,
      autoSplitCount: null,
      firstInstallmentDueDate: null,
      installments,
    };

    this.isSavingExpense.set(true);
    this.modalError.set('');
    const editId = this.editingExpenseId();
    const req = editId
      ? this.budgetService.updateExpense(weddingId, editId, payload)
      : this.budgetService.createExpense(weddingId, payload);

    req.subscribe({
      next: () => {
        this.isSavingExpense.set(false);
        this.closeModal();
        this.loadBudget(weddingId);
      },
      error: (err: unknown) => {
        this.isSavingExpense.set(false);
        this.modalError.set(
          extractApiErrorMessage(err, 'Could not save this expense. Please verify your details.'),
        );
        this.changeDetector.markForCheck();
      },
    });
  }

  toggleExpand(expenseId: string): void {
    this.expandedExpenseIds.update((curr) => ({
      ...curr,
      [expenseId]: !curr[expenseId],
    }));
  }

  toggleInstallmentPaid(expenseId: string, installmentId: string, nextPaid?: boolean): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.budgetService.toggleInstallment(weddingId, expenseId, installmentId, nextPaid).subscribe({
      next: () => this.loadBudget(weddingId),
      error: () => {
        this.errorMessage.set('Could not update installment payment status.');
        this.changeDetector.markForCheck();
      },
    });
  }

  toggleOneTimePaid(expense: Expense): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId || expense.installments.length > 0) return;

    const nextStatus =
      expense.status === ExpenseStatus.Paid ? ExpenseStatus.Pending : ExpenseStatus.Paid;

    const payload: SaveExpensePayload = {
      title: expense.title,
      category: expense.category,
      totalAmount: expense.totalAmount,
      supplierId: expense.supplierId,
      status: nextStatus,
      dueDate: expense.dueDate,
      paidDate: nextStatus === ExpenseStatus.Paid ? new Date().toISOString().slice(0, 10) : null,
      notes: expense.notes,
      autoSplitCount: null,
      firstInstallmentDueDate: null,
      installments: null,
    };

    this.budgetService.updateExpense(weddingId, expense.id, payload).subscribe({
      next: () => this.loadBudget(weddingId),
      error: () => {
        this.errorMessage.set('Could not update payment status.');
        this.changeDetector.markForCheck();
      },
    });
  }

  deleteExpense(expenseId: string): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.budgetService.deleteExpense(weddingId, expenseId).subscribe({
      next: () => {
        this.confirmingDeleteId.set(null);
        this.loadBudget(weddingId);
      },
      error: () => {
        this.confirmingDeleteId.set(null);
        this.errorMessage.set('Could not delete expense.');
        this.changeDetector.markForCheck();
      },
    });
  }

  private loadBudget(weddingId: string): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.budgetService.getBudgetSummary(weddingId).subscribe({
      next: (data) => {
        this.summary.set(data);
        this.isLoading.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoading.set(false);
        this.errorMessage.set('Could not load budget details. Please try again.');
        this.changeDetector.markForCheck();
      },
    });
  }
}
