import { DatePipe } from '@angular/common';
import {
  ChangeDetectorRef,
  Component,
  Input,
  OnChanges,
  SimpleChanges,
  effect,
  inject,
} from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { WeddingPermissionService } from '../../core/auth/wedding-permission.service';
import { WeddingContextService } from '../wedding/services/wedding-context.service';
import { WeddingTask, CreateWeddingTask, UpdateWeddingTask } from './models/wedding-task';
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
 * Task list and inline editor supporting status filters, starter checklist seeding, and `DeleteTasks` gating.
 */
@Component({
  selector: 'app-wedding-task-manager',
  imports: [DatePipe, ReactiveFormsModule],
  templateUrl: './wedding-task-manager.html',
  styleUrl: './wedding-task-manager.css',
})
export class WeddingTaskManager implements OnChanges {
  private readonly taskService = inject(WeddingTaskService);
  private readonly weddingContext = inject(WeddingContextService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input() weddingId: string | null = null;

  tasks: WeddingTask[] = [];
  filter: TaskFilter = 'all';
  editingTaskId: string | null = null;
  confirmingDeleteId: string | null = null;
  isModeAnimating = false;
  private modeAnimTimer: ReturnType<typeof setTimeout> | null = null;
  isLoading = false;
  isSaving = false;
  isAddingStarter = false;
  errorMessage = '';

  taskForm = new FormGroup({
    title: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    description: new FormControl('', { nonNullable: true }),
    dueDate: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  private lastLoadedWeddingId: string | null = null;

  constructor() {
    // Only follow WeddingContextService when no explicit @Input() weddingId is passed (supports embedded & routed use).
    effect(() => {
      const contextWeddingId = this.weddingContext.activeWeddingId();
      if (!this.weddingId && contextWeddingId && contextWeddingId !== this.lastLoadedWeddingId) {
        this.lastLoadedWeddingId = contextWeddingId;
        this.cancelEdit();
        this.loadTasks();
      }
    });
  }

  get activeWeddingId(): string | null {
    return this.weddingId ?? this.weddingContext.activeWeddingId();
  }

  get canDeleteTasks(): boolean {
    const role = this.weddingContext.currentUserRole();
    // Default open when embedded without WeddingContext role; backend enforces DeleteTasks either way.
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
    if (this.filter === 'open') return this.tasks.filter((t) => !t.isCompleted);
    if (this.filter === 'done') return this.tasks.filter((t) => t.isCompleted);
    return this.tasks;
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['weddingId']) {
      this.lastLoadedWeddingId = this.activeWeddingId;
      this.cancelEdit();
      this.loadTasks();
    }
  }

  setFilter(next: TaskFilter): void {
    this.filter = next;
  }

  /** Fetches all tasks for the active wedding. */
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
        this.isLoading = false;
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.errorMessage = 'Tasks could not be loaded. Please try again.';
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Creates or updates the task currently bound to `taskForm`. */
  saveTask(): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId) return;
    if (this.taskForm.invalid) {
      this.taskForm.markAllAsTouched();
      return;
    }

    const values = this.taskForm.getRawValue();
    const taskData = {
      title: values.title.trim(),
      description: values.description.trim() || null,
      dueDate: values.dueDate,
    };

    if (!taskData.title) {
      this.taskForm.controls.title.setErrors({ required: true });
      this.taskForm.controls.title.markAsTouched();
      return;
    }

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
        this.cancelEdit();
        this.loadTasks();
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isSaving = false;
        this.errorMessage = 'The task could not be saved. Please try again.';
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

    // Fan out creation requests with staggered offsets from today, then reload once all settle.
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

  editTask(task: WeddingTask): void {
    const modeChanged = this.editingTaskId !== task.id;
    this.editingTaskId = task.id;
    this.confirmingDeleteId = null;
    this.taskForm.reset({
      title: task.title,
      description: task.description ?? '',
      dueDate: task.dueDate ?? '',
    });
    if (modeChanged) {
      this.triggerModeAnimation();
    }
  }

  cancelEdit(): void {
    const wasEditing = this.editingTaskId !== null;
    this.editingTaskId = null;
    this.confirmingDeleteId = null;
    this.taskForm.reset({ title: '', description: '', dueDate: '' });
    if (wasEditing) {
      this.triggerModeAnimation();
    }
  }

  private triggerModeAnimation(): void {
    if (this.modeAnimTimer) {
      clearTimeout(this.modeAnimTimer);
    }
    this.isModeAnimating = false;
    this.changeDetector.detectChanges();
    this.isModeAnimating = true;
    this.modeAnimTimer = setTimeout(() => {
      this.isModeAnimating = false;
      this.changeDetector.markForCheck();
    }, 240);
  }

  /** Toggles a task's completion status without opening the editor. */
  toggleCompleted(task: WeddingTask): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId) return;
    this.taskService
      .updateTask(weddingId, task.id, {
        title: task.title,
        description: task.description,
        dueDate: task.dueDate ?? '',
        isCompleted: !task.isCompleted,
      })
      .subscribe({
        next: (updatedTask) => {
          this.tasks = this.tasks.map((item) => (item.id === updatedTask.id ? updatedTask : item));
          this.changeDetector.markForCheck();
        },
        error: () => {
          this.errorMessage = 'The task status could not be updated.';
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
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.errorMessage = 'The task could not be deleted.';
        this.confirmingDeleteId = null;
        this.changeDetector.markForCheck();
      },
    });
  }
}
