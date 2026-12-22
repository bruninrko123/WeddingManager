import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { WeddingRole } from '../../core/auth/auth.models';
import { AuthService } from '../../core/auth/auth.service';
import { I18nService } from '../../core/i18n/i18n.service';
import { WeddingMember } from '../wedding/models/wedding-member';
import { WeddingContextService } from '../wedding/services/wedding-context.service';
import { WeddingMemberService } from '../wedding/services/wedding-member';
import { WeddingTask } from './models/wedding-task';
import { WeddingTaskService } from './services/wedding-task';
import { WeddingTaskManager } from './wedding-task-manager';

describe('WeddingTaskManager', () => {
  const weddingId = 'w-1';
  const ownerId = 'u-owner';
  const partnerId = 'u-partner';
  const plannerId = 'u-planner';
  const memberId = 'u-member';

  const members: WeddingMember[] = [
    {
      userId: ownerId,
      name: 'Alice Owner',
      email: 'alice@example.com',
      bio: null,
      hasProfileImage: false,
      role: WeddingRole.Owner,
      joinedAt: '2026-01-01T00:00:00Z',
    },
    {
      userId: partnerId,
      name: 'Bob Partner',
      email: 'bob@example.com',
      bio: null,
      hasProfileImage: false,
      role: WeddingRole.Partner,
      joinedAt: '2026-01-02T00:00:00Z',
    },
    {
      userId: plannerId,
      name: 'Carol Planner',
      email: 'carol@example.com',
      bio: null,
      hasProfileImage: false,
      role: WeddingRole.Planner,
      joinedAt: '2026-01-03T00:00:00Z',
    },
    {
      userId: memberId,
      name: 'Dan Member',
      email: 'dan@example.com',
      bio: null,
      hasProfileImage: false,
      role: WeddingRole.Member,
      joinedAt: '2026-01-04T00:00:00Z',
    },
  ];

  const tasks: WeddingTask[] = [
    {
      id: 't-0',
      weddingId,
      title: 'Unassigned task',
      description: null,
      dueDate: null,
      isCompleted: false,
      assignees: [],
    },
    {
      id: 't-1',
      weddingId,
      title: 'Single assignee open',
      description: null,
      dueDate: '2027-05-01',
      isCompleted: false,
      assignees: [{ userId: ownerId, name: 'Alice Owner', hasProfileImage: false }],
    },
    {
      id: 't-4',
      weddingId,
      title: 'Four assignees done',
      description: null,
      dueDate: '2027-05-02',
      isCompleted: true,
      assignees: [
        { userId: ownerId, name: 'Alice Owner', hasProfileImage: false },
        { userId: partnerId, name: 'Bob Partner', hasProfileImage: false },
        { userId: plannerId, name: 'Carol Planner', hasProfileImage: false },
        { userId: memberId, name: 'Dan Member', hasProfileImage: false },
      ],
    },
  ];

  let fixture: ComponentFixture<WeddingTaskManager>;
  let component: WeddingTaskManager;
  let taskServiceSpy: {
    getTasks: ReturnType<typeof vi.fn>;
    createTask: ReturnType<typeof vi.fn>;
    updateTask: ReturnType<typeof vi.fn>;
    deleteTask: ReturnType<typeof vi.fn>;
  };
  let memberServiceSpy: { getMembers: ReturnType<typeof vi.fn> };
  let roleSignal: ReturnType<typeof signal<WeddingRole | null>>;
  let userSignal: ReturnType<typeof signal<{ id: string; name: string; email: string } | null>>;

  beforeEach(async () => {
    taskServiceSpy = {
      getTasks: vi.fn().mockReturnValue(of(tasks)),
      createTask: vi.fn().mockReturnValue(of(tasks[0])),
      updateTask: vi.fn().mockImplementation((_wId, taskId, payload) =>
        of({
          id: taskId,
          weddingId,
          title: payload.title,
          description: payload.description,
          dueDate: payload.dueDate,
          isCompleted: payload.isCompleted,
          assignees: [],
        }),
      ),
      deleteTask: vi.fn().mockReturnValue(of(undefined)),
    };

    memberServiceSpy = {
      getMembers: vi.fn().mockReturnValue(of(members)),
    };

    roleSignal = signal<WeddingRole | null>(WeddingRole.Owner);
    userSignal = signal({ id: ownerId, name: 'Alice Owner', email: 'alice@example.com' });

    await TestBed.configureTestingModule({
      imports: [WeddingTaskManager],
      providers: [
        provideRouter([]),
        { provide: WeddingTaskService, useValue: taskServiceSpy },
        { provide: WeddingMemberService, useValue: memberServiceSpy },
        {
          provide: WeddingContextService,
          useValue: {
            activeWeddingId: signal<string | null>(weddingId),
            currentUserRole: roleSignal,
            setOpenTaskCount: vi.fn(),
          },
        },
        {
          provide: AuthService,
          useValue: {
            currentUser: userSignal,
            isAuthenticated: signal(false),
          },
        },
      ],
    }).compileComponents();

    await TestBed.inject(I18nService).setLanguage('en');
    fixture = TestBed.createComponent(WeddingTaskManager);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('renders nothing for 0 assignees, a chip for 1, and an avatar stack with +N for 4', () => {
    const rows = Array.from(fixture.nativeElement.querySelectorAll('.task-row')) as HTMLElement[];
    expect(rows.length).toBe(3);

    const singleRow = rows.find((r) => r.textContent?.includes('Single assignee open'))!;
    expect(singleRow.querySelector('.assignee-chip')?.textContent?.trim()).toContain('Alice Owner');
    expect(singleRow.querySelector('.assignee-stack')).toBeNull();

    const unassignedRow = rows.find((r) => r.textContent?.includes('Unassigned task'))!;
    expect(unassignedRow.querySelector('.assignee-chip')).toBeNull();
    expect(unassignedRow.querySelector('.assignee-stack')).toBeNull();

    const multiRow = rows.find((r) => r.textContent?.includes('Four assignees done'))!;
    expect(multiRow.querySelector('.assignee-stack')).not.toBeNull();
    expect(multiRow.querySelectorAll('.assignee-stack app-user-avatar').length).toBe(3);
    expect(multiRow.querySelector('.assignee-more')?.textContent?.trim()).toBe('+1');
  });

  it('combines Assigned to me toggle pill cleanly with All / Open / Done filters', () => {
    expect(component.assignedToMeCount).toBe(2);

    component.toggleAssignedToMe();
    expect(component.filteredTasks.map((t) => t.id)).toEqual(['t-1', 't-4']);

    component.setFilter('open');
    expect(component.filteredTasks.map((t) => t.id)).toEqual(['t-1']);

    component.setFilter('done');
    expect(component.filteredTasks.map((t) => t.id)).toEqual(['t-4']);

    component.toggleAssignedToMe();
    component.setFilter('all');
    expect(component.filteredTasks.length).toBe(3);
  });

  it('allows Owner to select multiple assignees when creating a task', () => {
    component.openCreateModal();
    component.taskForm.setValue({
      title: 'Taste cakes',
      description: 'Bring notes',
      dueDate: '',
    });
    component.toggleAssignee(ownerId);
    component.toggleAssignee(plannerId);
    component.saveTask();

    expect(taskServiceSpy.createTask).toHaveBeenCalledWith(weddingId, {
      title: 'Taste cakes',
      description: 'Bring notes',
      dueDate: null,
      assigneeUserIds: [ownerId, plannerId],
    });
  });

  it('restricts Member to self toggle and preserves existing Owner assignee on save', () => {
    roleSignal.set(WeddingRole.Member);
    userSignal.set({ id: memberId, name: 'Dan Member', email: 'dan@example.com' });

    component.editTask(tasks[1]); // assigned to Owner only
    fixture.detectChanges();

    const buttons = Array.from(
      fixture.nativeElement.querySelectorAll('.assignee-option'),
    ) as HTMLButtonElement[];
    expect(buttons.length).toBe(4);

    const ownerBtn = buttons.find((b) => b.textContent?.includes('Alice Owner'))!;
    const memberBtn = buttons.find((b) => b.textContent?.includes('Dan Member'))!;
    const plannerBtn = buttons.find((b) => b.textContent?.includes('Carol Planner'))!;

    expect(ownerBtn.disabled).toBe(true);
    expect(plannerBtn.disabled).toBe(true);
    expect(memberBtn.disabled).toBe(false);
    expect(fixture.nativeElement.querySelector('.assignee-readonly-hint')).not.toBeNull();

    // Attempting to toggle Owner does nothing; toggling self adds Member while keeping Owner.
    component.toggleAssignee(ownerId);
    component.toggleAssignee(memberId);
    component.saveTask();

    expect(taskServiceSpy.updateTask).toHaveBeenCalledWith(weddingId, 't-1', {
      title: 'Single assignee open',
      description: null,
      dueDate: '2027-05-01',
      isCompleted: false,
      assigneeUserIds: [ownerId, memberId],
    });
  });

  it('omits assigneeUserIds when toggling task completion', () => {
    component.toggleCompleted(tasks[1]);

    expect(taskServiceSpy.updateTask).toHaveBeenCalledTimes(1);
    const sentPayload = taskServiceSpy.updateTask.mock.calls[0][2];
    expect(sentPayload.isCompleted).toBe(true);
    expect('assigneeUserIds' in sentPayload).toBe(false);
  });
});
