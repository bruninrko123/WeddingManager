import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { WeddingPermissionService } from '../../../../core/auth/wedding-permission.service';
import {
  SUPPLIER_CATEGORY_LABELS,
  SUPPLIER_STATUS_LABELS,
  Supplier,
  SupplierCategory,
  SupplierStatus,
} from '../../../suppliers/models/supplier';
import { SupplierService } from '../../../suppliers/services/supplier';
import { WeddingTask } from '../../../wedding-tasks/models/wedding-task';
import { WeddingTaskService } from '../../../wedding-tasks/services/wedding-task';
import { BudgetSummary } from '../../models/budget';
import { BudgetService } from '../../services/budget';
import { WeddingContextService } from '../../services/wedding-context.service';

interface CountdownParts {
  status: 'upcoming' | 'today' | 'past' | 'tbd';
  days: number;
  hours: number;
  minutes: number;
  seconds: number;
  caption: string;
}

/**
 * Workspace dashboard showing the split editorial hero, live countdown,
 * planning progress, permission-aware quick actions, upcoming tasks, and recent suppliers.
 */
@Component({
  selector: 'app-wedding-overview',
  imports: [CurrencyPipe, DatePipe, DecimalPipe, RouterLink],
  templateUrl: './wedding-overview.html',
  styleUrl: './wedding-overview.css',
})
export class WeddingOverviewComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly taskService = inject(WeddingTaskService);
  private readonly supplierService = inject(SupplierService);
  private readonly budgetService = inject(BudgetService);
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  readonly tasks = signal<WeddingTask[]>([]);
  readonly isLoadingTasks = signal(false);
  readonly taskError = signal('');

  readonly suppliers = signal<Supplier[]>([]);
  readonly isLoadingSuppliers = signal(false);
  readonly supplierError = signal('');

  readonly budgetSummary = signal<BudgetSummary | null>(null);
  readonly isLoadingBudget = signal(false);

  readonly nowTimestamp = signal(Date.now());

  readonly canManageSuppliers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageSuppliers'),
  );
  readonly canViewSuppliers = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ViewSuppliers'),
  );
  readonly canUploadImages = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'UploadImages'),
  );
  readonly canManageBudget = computed(() =>
    this.permissionService.hasPermission(this.weddingContext.currentUserRole(), 'ManageBudget'),
  );

  readonly completedCount = computed(() => this.tasks().filter((t) => t.isCompleted).length);
  readonly totalCount = computed(() => this.tasks().length);
  readonly progressPercent = computed(() => {
    const total = this.totalCount();
    return total > 0 ? Math.round((this.completedCount() / total) * 100) : 0;
  });

  readonly nextTasks = computed(() =>
    [...this.tasks()]
      .filter((t) => !t.isCompleted)
      .sort((a, b) => {
        if (a.dueDate && b.dueDate) return a.dueDate.localeCompare(b.dueDate);
        if (a.dueDate) return -1;
        if (b.dueDate) return 1;
        return a.title.localeCompare(b.title);
      })
      .slice(0, 5),
  );

  readonly recentSuppliers = computed(() => this.suppliers().slice(0, 5));

  readonly budgetDonutDash = computed(() => {
    const circumference = 2 * Math.PI * 36;
    const pct = Math.min(100, Math.max(0, this.budgetSummary()?.percentageUsed ?? 0));
    const filled = (pct / 100) * circumference;
    return `${filled.toFixed(1)} ${circumference.toFixed(1)}`;
  });

  readonly budgetToneClass = computed(() => {
    const pct = this.budgetSummary()?.percentageUsed ?? 0;
    if (pct > 100) return 'ring-danger';
    if (pct >= 85) return 'ring-amber';
    return 'ring-sage';
  });

  readonly countdown = computed<CountdownParts>(() => {
    const dateStr = this.weddingContext.activeWedding()?.weddingDate;
    if (!dateStr) {
      return {
        status: 'tbd',
        days: 0,
        hours: 0,
        minutes: 0,
        seconds: 0,
        caption: 'Set your wedding date in Settings',
      };
    }

    const now = new Date(this.nowTimestamp());
    const target = new Date(`${dateStr}T00:00:00`);
    const todayStart = new Date(now);
    todayStart.setHours(0, 0, 0, 0);

    if (
      target.getFullYear() === todayStart.getFullYear() &&
      target.getMonth() === todayStart.getMonth() &&
      target.getDate() === todayStart.getDate()
    ) {
      return {
        status: 'today',
        days: 0,
        hours: 0,
        minutes: 0,
        seconds: 0,
        caption: 'Today is the celebration — enjoy every moment',
      };
    }

    const diffMs = target.getTime() - now.getTime();
    if (diffMs <= 0) {
      return {
        status: 'past',
        days: 0,
        hours: 0,
        minutes: 0,
        seconds: 0,
        caption: 'Celebrated — timeless memories made',
      };
    }

    const totalSeconds = Math.floor(diffMs / 1000);
    const days = Math.floor(totalSeconds / 86400);
    const hours = Math.floor((totalSeconds % 86400) / 3600);
    const minutes = Math.floor((totalSeconds % 3600) / 60);
    const seconds = totalSeconds % 60;

    return {
      status: 'upcoming',
      days,
      hours,
      minutes,
      seconds,
      caption: 'Until the celebration begins',
    };
  });

  constructor() {
    const timer = setInterval(() => {
      this.nowTimestamp.set(Date.now());
    }, 1000);
    this.destroyRef.onDestroy(() => clearInterval(timer));

    // Reload tasks & suppliers whenever the user switches to a different active wedding.
    effect(() => {
      const weddingId = this.weddingContext.activeWeddingId();
      if (!weddingId) {
        this.tasks.set([]);
        this.suppliers.set([]);
        this.budgetSummary.set(null);
        return;
      }
      this.loadTasks(weddingId);
      if (this.canViewSuppliers()) {
        this.loadSuppliers(weddingId);
      } else {
        this.suppliers.set([]);
      }
      if (this.canManageBudget()) {
        this.loadBudget(weddingId);
      } else {
        this.budgetSummary.set(null);
      }
    });
  }

  padUnit(value: number): string {
    return String(value).padStart(2, '0');
  }

  getSupplierStatusLabel(status: SupplierStatus): string {
    return SUPPLIER_STATUS_LABELS[status] ?? 'Researching';
  }

  getSupplierStatusClass(status: SupplierStatus): string {
    if (status === SupplierStatus.Booked) return 'badge-booked';
    if (status === SupplierStatus.Quoted) return 'badge-quoted';
    return 'badge-researching';
  }

  getSupplierCategoryLabel(category: SupplierCategory | null | undefined): string {
    return SUPPLIER_CATEGORY_LABELS[category ?? SupplierCategory.Other] ?? 'Other';
  }

  /** Toggles a task's completion status inline from the overview "Upcoming tasks" list. */
  toggleTask(task: WeddingTask): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.taskError.set('');
    this.taskService
      .updateTask(weddingId, task.id, {
        title: task.title,
        description: task.description,
        dueDate: task.dueDate ?? null,
        isCompleted: !task.isCompleted,
      })
      .subscribe({
        next: (updated) => {
          this.tasks.update((list) => {
            const nextList = list.map((item) => (item.id === updated.id ? updated : item));
            this.weddingContext.setOpenTaskCount(nextList.filter((t) => !t.isCompleted).length);
            return nextList;
          });
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.taskError.set('Could not update task status. Please try again.');
          this.changeDetector.markForCheck();
        },
      });
  }

  private loadTasks(weddingId: string): void {
    this.isLoadingTasks.set(true);
    this.taskError.set('');
    const sub = this.taskService.getTasks(weddingId).subscribe({
      next: (tasks) => {
        this.tasks.set(tasks);
        this.weddingContext.setOpenTaskCount(tasks.filter((t) => !t.isCompleted).length);
        this.isLoadingTasks.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingTasks.set(false);
        this.taskError.set('Tasks could not be loaded right now.');
        this.changeDetector.markForCheck();
      },
    });
    this.destroyRef.onDestroy(() => sub.unsubscribe());
  }

  private loadSuppliers(weddingId: string): void {
    this.isLoadingSuppliers.set(true);
    this.supplierError.set('');
    const sub = this.supplierService.getSuppliers(weddingId).subscribe({
      next: (suppliers) => {
        this.suppliers.set(suppliers);
        this.isLoadingSuppliers.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingSuppliers.set(false);
        this.supplierError.set('Suppliers could not be loaded right now.');
        this.changeDetector.markForCheck();
      },
    });
    this.destroyRef.onDestroy(() => sub.unsubscribe());
  }

  private loadBudget(weddingId: string): void {
    this.isLoadingBudget.set(true);
    const sub = this.budgetService.getBudgetSummary(weddingId).subscribe({
      next: (summary) => {
        this.budgetSummary.set(summary);
        this.isLoadingBudget.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.budgetSummary.set(null);
        this.isLoadingBudget.set(false);
        this.changeDetector.markForCheck();
      },
    });
    this.destroyRef.onDestroy(() => sub.unsubscribe());
  }
}
