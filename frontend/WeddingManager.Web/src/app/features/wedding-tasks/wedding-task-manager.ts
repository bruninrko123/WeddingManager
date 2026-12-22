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
import { AuthService } from '../../core/auth/auth.service';
import { WeddingPermissionService } from '../../core/auth/wedding-permission.service';
import { I18nService } from '../../core/i18n/i18n.service';
import type { TranslationKey } from '../../core/i18n/i18n.types';
import { LocalDatePipe } from '../../core/i18n/local-date.pipe';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UserAvatarComponent } from '../../shared/components/user-avatar/user-avatar';
import { WeddingMember } from '../wedding/models/wedding-member';
import { WeddingContextService } from '../wedding/services/wedding-context.service';
import { WeddingMemberService } from '../wedding/services/wedding-member';
import { CreateWeddingTask, UpdateWeddingTask, WeddingTask } from './models/wedding-task';
import { WeddingTaskService } from './services/wedding-task';

type TaskFilter = 'all' | 'open' | 'done';

const UNASSIGNED_FILTER_VALUE = '__unassigned__';

const STARTER_CHECKLIST: { titleKey: TranslationKey; descKey: TranslationKey; offsetDays: number }[] = [
  { titleKey: 'tasks.starter1Title', descKey: 'tasks.starter1Desc', offsetDays: 14 },
  { titleKey: 'tasks.starter2Title', descKey: 'tasks.starter2Desc', offsetDays: 30 },
  { titleKey: 'tasks.starter3Title', descKey: 'tasks.starter3Desc', offsetDays: 45 },
  { titleKey: 'tasks.starter4Title', descKey: 'tasks.starter4Desc', offsetDays: 60 },
  { titleKey: 'tasks.starter5Title', descKey: 'tasks.starter5Desc', offsetDays: 75 },
  { titleKey: 'tasks.starter6Title', descKey: 'tasks.starter6Desc', offsetDays: 90 },
];

/**
 * Full-width divider-based wedding checklist with optional due dates,
 * multi-assignee collaboration, modal composer, starter checklist seeding,
 * and `DeleteTasks` / `AssignTasks` gating.
 */
@Component({
  selector: 'app-wedding-task-manager',
  imports: [LocalDatePipe, TranslatePipe, ReactiveFormsModule, UserAvatarComponent],
  templateUrl: './wedding-task-manager.html',
  styleUrl: './wedding-task-manager.css',
})
export class WeddingTaskManager implements OnInit, OnChanges {
  private readonly taskService = inject(WeddingTaskService);
  private readonly weddingContext = inject(WeddingContextService);
  private readonly weddingMemberService = inject(WeddingMemberService);
  private readonly permissionService = inject(WeddingPermissionService);
  private readonly authService = inject(AuthService);
  private readonly i18n = inject(I18nService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly changeDetector = inject(ChangeDetectorRef);

  @Input() weddingId: string | null = null;

  readonly unassignedFilterValue = UNASSIGNED_FILTER_VALUE;

  tasks: WeddingTask[] = [];
  members: WeddingMember[] = [];
  filter: TaskFilter = 'all';
  assignedToMeOnly = false;
  selectedAssigneeFilter = '';
  selectedAssigneeIds = new Set<string>();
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
        this.assignedToMeOnly = false;
        this.selectedAssigneeFilter = '';
        this.closeComposer();
        this.loadTasks();
        this.loadMembers();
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

  get currentUserId(): string | null {
    return this.authService.currentUser()?.id ?? null;
  }

  get canDeleteTasks(): boolean {
    const role = this.weddingContext.currentUserRole();
    if (!role) return true;
    return this.permissionService.hasPermission(role, 'DeleteTasks');
  }

  get canAssignAnyone(): boolean {
    return this.permissionService.hasPermission(
      this.weddingContext.currentUserRole(),
      'AssignTasks',
    );
  }

  get openCount(): number {
    return this.tasks.filter((t) => !t.isCompleted).length;
  }

  get doneCount(): number {
    return this.tasks.filter((t) => t.isCompleted).length;
  }

  get assignedToMeCount(): number {
    const uid = this.currentUserId;
    if (!uid) return 0;
    return this.tasks.filter((t) => (t.assignees ?? []).some((a) => a.userId === uid)).length;
  }

  get filteredTasks(): WeddingTask[] {
    let list = this.tasks;
    if (this.filter === 'open') list = list.filter((t) => !t.isCompleted);
    if (this.filter === 'done') list = list.filter((t) => t.isCompleted);

    if (this.assignedToMeOnly && this.currentUserId) {
      const uid = this.currentUserId;
      list = list.filter((t) => (t.assignees ?? []).some((a) => a.userId === uid));
    } else if (this.selectedAssigneeFilter === UNASSIGNED_FILTER_VALUE) {
      list = list.filter((t) => (t.assignees ?? []).length === 0);
    } else if (this.selectedAssigneeFilter) {
      const filterUserId = this.selectedAssigneeFilter;
      list = list.filter((t) => (t.assignees ?? []).some((a) => a.userId === filterUserId));
    }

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
      this.assignedToMeOnly = false;
      this.selectedAssigneeFilter = '';
      this.closeComposer();
      this.loadTasks();
      this.loadMembers();
    }
  }

  setFilter(next: TaskFilter): void {
    this.filter = next;
  }

  toggleAssignedToMe(): void {
    this.assignedToMeOnly = !this.assignedToMeOnly;
    if (this.assignedToMeOnly) {
      this.selectedAssigneeFilter = '';
    }
  }

  onAssigneeFilterChange(value: string): void {
    this.selectedAssigneeFilter = value;
    if (value) {
      this.assignedToMeOnly = false;
    }
  }

  isAssigneeSelected(userId: string): boolean {
    return this.selectedAssigneeIds.has(userId);
  }

  canToggleAssignee(userId: string): boolean {
    return this.canAssignAnyone || (this.currentUserId !== null && userId === this.currentUserId);
  }

  toggleAssignee(userId: string): void {
    if (!this.canToggleAssignee(userId)) return;
    if (this.selectedAssigneeIds.has(userId)) {
      this.selectedAssigneeIds.delete(userId);
    } else {
      this.selectedAssigneeIds.add(userId);
    }
  }

  getAssigneeNames(task: WeddingTask): string {
    return (task.assignees ?? []).map((a) => a.name).join(', ');
  }

  getAssigneeAriaLabel(task: WeddingTask): string {
    return this.i18n.t('tasks.assignedToAria', { names: this.getAssigneeNames(task) });
  }

  isOverdue(task: WeddingTask): boolean {
    if (task.isCompleted || !task.dueDate) return false;
    const today = new Date().toISOString().slice(0, 10);
    return task.dueDate < today;
  }

  openCreateModal(): void {
    this.editingTaskId = null;
    this.confirmingDeleteId = null;
    this.selectedAssigneeIds = new Set<string>();
    this.taskForm.reset({ title: '', description: '', dueDate: '' });
    this.isComposerOpen = true;
  }

  editTask(task: WeddingTask): void {
    this.editingTaskId = task.id;
    this.confirmingDeleteId = null;
    this.selectedAssigneeIds = new Set((task.assignees ?? []).map((a) => a.userId));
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
    this.selectedAssigneeIds = new Set<string>();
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
        this.errorMessage = this.i18n.t('tasks.loadError');
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Fetches current wedding members for assignee pills and toolbar filtering. */
  loadMembers(): void {
    const weddingId = this.activeWeddingId;
    if (!weddingId) {
      this.members = [];
      return;
    }

    this.weddingMemberService.getMembers(weddingId).subscribe({
      next: (members) => {
        this.members = members;
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.members = [];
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
      assigneeUserIds: Array.from(this.selectedAssigneeIds),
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
        this.errorMessage = this.i18n.t('tasks.saveError');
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
        title: this.i18n.t(item.titleKey),
        description: this.i18n.t(item.descKey),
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
        this.errorMessage = this.i18n.t('tasks.starterError');
        this.loadTasks();
        this.changeDetector.markForCheck();
      },
    });
  }

  /** Toggles a task's completion status inline without altering assignees. */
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
          this.errorMessage = this.i18n.t('tasks.updateError');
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
        this.errorMessage = this.i18n.t('tasks.deleteError');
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
