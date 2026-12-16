import { DatePipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  DestroyRef,
  HostListener,
  Input,
  OnChanges,
  OnInit,
  SimpleChanges,
  effect,
  inject,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { forkJoin } from 'rxjs';
import { WeddingPermissionService } from '../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../wedding/services/wedding-context.service';
import { CreateWeddingTask, UpdateWeddingTask, WeddingTask } from './models/wedding-task';
import { WeddingTaskService } from './services/wedding-task';

type TaskFilter = 'all' | 'open' | 'done';

const STARTER_CHECKLIST: { title: string; description: string; offsetDays: number }[] = [
  {
    title: 'Confirm guest list estimate & budget',
    description: 'Align on headcount and overall priorities before booking venues.',
    offsetDays: 14,
  },
  {
    title: 'Shortlist and tour ceremony & reception venues',
    description: 'Compare available dates, capacity, and included amenities.',
    offsetDays: 30,
  },
  {
    title: 'Book photographer & videographer',
    description: 'Review portfolios and lock in your celebration date.',
    offsetDays: 45,
  },
  {
    title: 'Select catering & tasting menu',
    description: 'Finalize dietary accommodations and service style.',
    offsetDays: 60,
  },
  {
    title: 'Send save-the-dates',
    description: 'Share date and city details with out-of-town guests.',
    offsetDays: 75,
  },
  {
    title: 'Finalize day-of timeline & vendor contacts',
    description: 'Confirm arrival windows and point-of-contact details.',
    offsetDays: 90,
  },
];

/**
 * Full-width divider-based wedding checklist with optional due dates,
 * modal composer, starter checklist seeding, and `DeleteTasks` gating.
 */
@Component({
  selector: 'app-wedding-task-manager',
  imports: [DatePipe, ReactiveFormsModule],
  templateUrl: './wedding-task-manager.html',
  styleUrl: './wedding-task-manager.css',
})
export class WeddingTaskManager implements OnInit, OnChanges {
  private readonly taskService = inject(WeddingTaskService);
  private readonly weddingContext = inject(WeddingContextService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input() weddingId: string | null = null;

  tasks: WeddingTask[] = [];
  filter: TaskFilter = 'all';
  editingTaskId: string | null = null;
  isComposerOpen = false;
  confirmingDeleteId: string | null = null;
  isLoading = false;
  isSaving = false;
  isAddingStarter = false;
  errorMessage = '';

  taskForm = new FormGroup({
    title: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    description: new FormControl('', { nonNullable: true }),
    dueDate: new FormControl('', { nonNullable: true }),
  });

  private lastLoadedWeddingId: string | null = null;

  constructor() {
    effect(() => {
      const contextWeddingId = this.weddingContext.activeWeddingId();
      if (!this.weddingId && contextWeddingId && contextWeddingId !== this.lastLoadedWeddingId) {
        this.lastLoadedWeddingId = contextWeddingId;
        this.closeComposer();
        this.loadTasks();
      }
    });
  }

  ngOnInit(): void {
    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((params) => {
        if (params.get('compose') === '1') {
          this.openCreateModal();
          void this.router.navigate([], {
            relativeTo: this.route,
            queryParams: { compose: null },
            queryParamsHandling: 'merge',
            replaceUrl: true,
          });
        }
      });
  }

  @HostListener('document:keydown.escape')
  onEscapeKey(): void {
    if (this.isComposerOpen) {
      this.closeComposer();
    }
  }

  get activeWeddingId(): string | null {
    return this.weddingId ?? this.weddingContext.activeWeddingId();
  }

  get canDeleteTasks(): boolean {
    const role = this.weddingContext.currentUserRole();
    if (!role) return true;
    return this.permissionService.hasPermission(role, 'DeleteTasks');
  }

  get openCount(): number {
    return this.tasks.filter((t) => !t.isCompleted).length;
  }

  get doneCount(): number {
    return this.tasks.filter((t) => t.isCompleted).length;
  }

  get filteredTasks(): WeddingTask[] {
    let list = this.tasks;
    if (this.filter === 'open') list = list.filter((t) => !t.isCompleted);
    if (this.filter === 'done') list = list.filter((t) => t.isCompleted);
    return [...list].sort((a, b) => {
      if (a.isCompleted !== b.isCompleted) return a.isCompleted ? 1 : -1;
      if (a.dueDate && b.dueDate) return a.dueDate.localeCompare(b.dueDate);
      if (a.dueDate) return -1;
      if (b.dueDate) return 1;
      return a.title.localeCompare(b.title);
    });
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['weddingId']) {
      this.lastLoadedWeddingId = this.activeWeddingId;
      this.closeComposer();
      this.loadTasks();
    }
  }

  setFilter(next: TaskFilter): void {
    this.filter = next;
  }

  isOverdue(task: WeddingTask): boolean {
    if (task.isCompleted || !task.dueDate) return false;
    const today = new Date().toISOString().slice(0, 10);
    return task.dueDate < today;
  }

  openCreateModal(): void {
    this.editingTaskId = null;
    this.confirmingDeleteId = null;
    this.taskForm.reset({ title: '', description: '', dueDate: '' });
    this.isComposerOpen = true;
  }

  editTask(task: WeddingTask): void {
    this.editingTaskId = task.id;
    this.confirmingDeleteId = null;
    this.taskForm.reset({
      title: task.title,
      description: task.description ?? '',
      dueDate: task.dueDate ?? '',
    });
    this.isComposerOpen = true;
  }

  closeComposer(): void {
    this.editingTaskId = null;
    this.isComposerOpen = false;
    this.taskForm.reset({ title: '', description: '', dueDate: '' });
  }

  /** Fetches all tasks for the active wedding and updates the sidebar badge count. */
  loadTasks(): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId) {
      this.tasks = [];
      return;
    }

    this.isLoading = true;
    this.errorMessage = '';
    this.taskService.getTasks(weddingId).subscribe({
      next: (tasks) => {
        this.tasks = tasks;
        this.syncOpenTaskBadge();
        this.isLoading = false;
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.errorMessage = 'Could not load your tasks. Please try again.';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Creates or updates the task currently bound to `taskForm`. */
  saveTask(): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId || this.isSaving) return;
    if (this.taskForm.invalid) {
      this.taskForm.markAllAsTouched();
      return;
    }

    const values = this.taskForm.getRawValue();
    const trimmedTitle = values.title.trim();
    if (!trimmedTitle) {
      this.taskForm.controls.title.setErrors({ required: true });
      this.taskForm.controls.title.markAsTouched();
      return;
    }

    const taskData = {
      title: trimmedTitle,
      description: values.description.trim() || null,
      dueDate: values.dueDate ? values.dueDate : null,
    };

    this.isSaving = true;
    this.errorMessage = '';
    const request = this.editingTaskId
      ? this.taskService.updateTask(weddingId, this.editingTaskId, {
          ...taskData,
          isCompleted:
            this.tasks.find((task) => task.id === this.editingTaskId)?.isCompleted ?? false,
        } satisfies UpdateWeddingTask)
      : this.taskService.createTask(weddingId, taskData satisfies CreateWeddingTask);

    request.subscribe({
      next: () => {
        this.isSaving = false;
        this.closeComposer();
        this.loadTasks();
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isSaving = false;
        this.errorMessage = 'Could not save the task. Please try again.';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Seeds an opt-in 6-item starter checklist with staggered due dates in parallel. */
  addStarterChecklist(): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId || this.isAddingStarter) return;

    this.isAddingStarter = true;
    this.errorMessage = '';

    const requests = STARTER_CHECKLIST.map((item) => {
      const due = new Date();
      due.setDate(due.getDate() + item.offsetDays);
      const dueDate = due.toISOString().slice(0, 10);
      return this.taskService.createTask(weddingId, {
        title: item.title,
        description: item.description,
        dueDate,
      });
    });

    forkJoin(requests).subscribe({
      next: () => {
        this.isAddingStarter = false;
        this.loadTasks();
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isAddingStarter = false;
        this.errorMessage = 'Could not add the starter checklist. Please try again.';
        this.loadTasks();
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Toggles a task's completion status inline. */
  toggleCompleted(task: WeddingTask): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId) return;
    this.taskService
      .updateTask(weddingId, task.id, {
        title: task.title,
        description: task.description,
        dueDate: task.dueDate ?? null,
        isCompleted: !task.isCompleted,
      })
      .subscribe({
        next: (updatedTask) => {
          this.tasks = this.tasks.map((item) => (item.id === updatedTask.id ? updatedTask : item));
          this.syncOpenTaskBadge();
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.errorMessage = 'Could not update the task status.';
          this.changeDetector.markForCheck();
        },
      });
  }

  /** Permanently deletes a task when `canDeleteTasks` permits. */
  deleteTask(taskId: string): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId || !this.canDeleteTasks) return;
    this.taskService.deleteTask(weddingId, taskId).subscribe({
      next: () => {
        this.tasks = this.tasks.filter((task) => task.id !== taskId);
        this.confirmingDeleteId = null;
        this.syncOpenTaskBadge();
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.errorMessage = 'Could not delete the task.';
        this.confirmingDeleteId = null;
        this.changeDetector.markForCheck();
      },
    });
  }

  private syncOpenTaskBadge(): void {
    if (!this.weddingId) {
      this.weddingContext.setOpenTaskCount(this.openCount);
    }
  }
}
