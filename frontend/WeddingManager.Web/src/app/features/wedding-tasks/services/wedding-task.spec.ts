import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { WeddingTaskService } from './wedding-task';
import { environment } from '../../../../environments/environment';

describe('WeddingTaskService', () => {
  let service: WeddingTaskService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(WeddingTaskService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('creates an undated task with dueDate set to null', () => {
    const weddingId = 'w-123';
    service
      .createTask(weddingId, {
        title: 'Choose vows playlist',
        description: null,
        dueDate: null,
      })
      .subscribe((task) => {
        expect(task.dueDate).toBeNull();
      });

    const req = httpMock.expectOne(`${environment.apiUrl}/api/weddings/${weddingId}/tasks`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({
      title: 'Choose vows playlist',
      description: null,
      dueDate: null,
    });
    req.flush({
      id: 't-1',
      weddingId,
      title: 'Choose vows playlist',
      description: '',
      dueDate: null,
      isCompleted: false,
      assignees: [],
    });
  });

  it('updates task completion while preserving null dueDate', () => {
    const weddingId = 'w-123';
    const taskId = 't-1';
    service
      .updateTask(weddingId, taskId, {
        title: 'Choose vows playlist',
        description: '',
        dueDate: null,
        isCompleted: true,
      })
      .subscribe((updated) => {
        expect(updated.isCompleted).toBe(true);
        expect(updated.dueDate).toBeNull();
      });

    const req = httpMock.expectOne(
      `${environment.apiUrl}/api/weddings/${weddingId}/tasks/${taskId}`,
    );
    expect(req.request.method).toBe('PUT');
    expect(req.request.body.dueDate).toBeNull();
    req.flush({
      id: taskId,
      weddingId,
      title: 'Choose vows playlist',
      description: '',
      dueDate: null,
      isCompleted: true,
      assignees: [],
    });
  });
});
