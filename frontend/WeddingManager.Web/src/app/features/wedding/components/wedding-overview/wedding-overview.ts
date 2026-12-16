import { DatePipe } from '@angular/common';
import { ChangeDetectorRef, Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { WeddingTask } from '../../../wedding-tasks/models/wedding-task';
import { WeddingTaskService } from '../../../wedding-tasks/services/wedding-task';
import { WeddingContextService } from '../../services/wedding-context.service';

/** Workspace dashboard showing the wedding countdown, task progress, and next upcoming tasks. */
@Component({
  selector: 'app-wedding-overview',
  imports: [DatePipe, RouterLink],
  templateUrl: './wedding-overview.html',
  styleUrl: './wedding-overview.css',
})
export class WeddingOverviewComponent {
  readonly weddingContext = inject(WeddingContextService);
  private readonly taskService = inject(WeddingTaskService);
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  readonly tasks = signal<WeddingTask[]>([]);
  readonly isLoadingTasks = signal(false);
  readonly taskError = signal('');

  readonly completedCount = computed(() => this.tasks().filter((t) => t.isCompleted).length);
  readonly totalCount = computed(() => this.tasks().length);
  readonly progressPercent = computed(() => {
    const total = this.totalCount();
    return total > 0 ? Math.round((this.completedCount() / total) * 100) : 0;
  });

  readonly nextTasks = computed(() =>
    [...this.tasks()]
      .filter((t) => !t.isCompleted)
      .sort((a, b) => (a.dueDate ?? '9999-12-31').localeCompare(b.dueDate ?? '9999-12-31'))
      .slice(0, 5),
  );

  readonly countdown = computed(() => {
    const dateStr = this.weddingContext.activeWedding()?.weddingDate;
    if (!dateStr) return { value: 'TBD', caption: 'Set your wedding date in Settings' };
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const target = new Date(`${dateStr}T00:00:00`);
    const days = Math.round((target.getTime() - today.getTime()) / (1000 * 60 * 60 * 24));
    if (days > 1) return { value: `${days} days`, caption: 'Until the celebration' };
    if (days === 1) return { value: '1 day', caption: 'Tomorrow is the day' };
    if (days === 0) return { value: 'Today', caption: 'Enjoy every moment' };
    return { value: 'Celebrated', caption: 'Memories made' };
  });

  constructor() {
    // Reload tasks whenever the user switches to a different active wedding.
    effect(() => {
      const weddingId = this.weddingContext.activeWeddingId();
      if (!weddingId) {
        this.tasks.set([]);
        return;
      }
      this.loadTasks(weddingId);
    });
  }

  /** Toggles a task's completion status inline from the overview "Next tasks" list. */
  toggleTask(task: WeddingTask): void {
    const weddingId = this.weddingContext.activeWeddingId();
    if (!weddingId) return;

    this.taskError.set('');
    this.taskService
      .updateTask(weddingId, task.id, {
        title: task.title,
        description: task.description,
        dueDate: task.dueDate ?? '',
        isCompleted: !task.isCompleted,
      })
      .subscribe({
        next: (updated) => {
          this.tasks.update((list) => list.map((item) => (item.id === updated.id ? updated : item)));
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
        this.isLoadingTasks.set(false);
        this.changeDetector.markForCheck();
      },
      error: () => {
        this.isLoadingTasks.set(false);
        this.taskError.set('Tasks could not be loaded.');
        this.changeDetector.markForCheck();
      },
    });
    this.destroyRef.onDestroy(() => sub.unsubscribe());
  }
}
