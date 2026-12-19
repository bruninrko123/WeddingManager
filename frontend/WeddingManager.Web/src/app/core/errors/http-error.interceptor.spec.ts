import { HttpClient, HttpContext, HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ErrorNotificationService } from './error-notification.service';
import { httpErrorInterceptor, SKIP_GLOBAL_ERROR_TOAST } from './http-error.interceptor';

describe('httpErrorInterceptor', () => {
  let http: HttpClient;
  let httpTesting: HttpTestingController;
  let notifications: ErrorNotificationService;
  let consoleErrorSpy: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([httpErrorInterceptor])),
        provideHttpClientTesting(),
      ],
    });

    http = TestBed.inject(HttpClient);
    httpTesting = TestBed.inject(HttpTestingController);
    notifications = TestBed.inject(ErrorNotificationService);
    notifications.clear();
    consoleErrorSpy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
  });

  afterEach(() => {
    httpTesting.verify();
    notifications.clear();
    consoleErrorSpy.mockRestore();
  });

  it('notifies and logs structured telemetry on 5xx ProblemDetails and rethrows', () => {
    let caughtError: unknown;
    http.post('/api/account/avatar', {}).subscribe({
      error: (err: unknown) => {
        caughtError = err;
      },
    });

    const req = httpTesting.expectOne('/api/account/avatar');
    req.flush(
      {
        status: 500,
        title: 'Internal Server Error',
        detail: 'Sensitive detail should not leak',
        errorCode: 'internal_server_error',
        errorId: 'err-500-1',
        traceId: 'trace-500-1',
      },
      { status: 500, statusText: 'Internal Server Error' },
    );

    expect(caughtError).toBeInstanceOf(HttpErrorResponse);
    expect(consoleErrorSpy).toHaveBeenCalledWith('[WedPilot API Error]', {
      method: 'POST',
      url: '/api/account/avatar',
      status: 500,
      errorCode: 'internal_server_error',
      errorId: 'err-500-1',
      traceId: 'trace-500-1',
    });

    expect(notifications.notifications()).toHaveLength(1);
    expect(notifications.notifications()[0].message).toContain('Reference: err-500-1');
    expect(notifications.notifications()[0].message).not.toContain('Sensitive detail');
  });

  it('notifies on 403 forbidden and network (status 0) errors and rethrows', () => {
    let err403: unknown;
    http.delete('/api/weddings/1').subscribe({
      error: (err: unknown) => {
        err403 = err;
      },
    });

    httpTesting
      .expectOne('/api/weddings/1')
      .flush(
        { status: 403, errorCode: 'forbidden', detail: 'Only owners can delete this wedding.' },
        { status: 403, statusText: 'Forbidden' },
      );

    expect(err403).toBeInstanceOf(HttpErrorResponse);
    expect(notifications.notifications()).toHaveLength(1);
    expect(notifications.notifications()[0].message).toBe('Only owners can delete this wedding.');

    let errNetwork: unknown;
    http.get('/api/weddings').subscribe({
      error: (err: unknown) => {
        errNetwork = err;
      },
    });

    httpTesting.expectOne('/api/weddings').error(new ProgressEvent('error'));
    expect(errNetwork).toBeInstanceOf(HttpErrorResponse);
    expect(notifications.notifications()).toHaveLength(2);
    expect(notifications.notifications()[1].status).toBe(0);
  });

  it('does not notify on 400, 401, 404, or 409 client errors while still rethrowing', () => {
    for (const status of [400, 401, 404, 409]) {
      let caught: unknown;
      http.get(`/api/test/${status}`).subscribe({
        error: (err: unknown) => {
          caught = err;
        },
      });

      httpTesting
        .expectOne(`/api/test/${status}`)
        .flush({ status, detail: `Error ${status}` }, { status, statusText: 'Client Error' });

      expect(caught).toBeInstanceOf(HttpErrorResponse);
    }

    expect(notifications.notifications()).toHaveLength(0);
    expect(consoleErrorSpy).not.toHaveBeenCalled();
  });

  it('suppresses toast notifications when SKIP_GLOBAL_ERROR_TOAST is set or responseType is blob', () => {
    let skippedErr: unknown;
    http
      .get('/api/probe', {
        context: new HttpContext().set(SKIP_GLOBAL_ERROR_TOAST, true),
      })
      .subscribe({
        error: (err: unknown) => {
          skippedErr = err;
        },
      });

    httpTesting
      .expectOne('/api/probe')
      .flush({ status: 500, errorId: 'err-skip' }, { status: 500, statusText: 'Server Error' });

    expect(skippedErr).toBeInstanceOf(HttpErrorResponse);
    expect(notifications.notifications()).toHaveLength(0);
    expect(consoleErrorSpy).toHaveBeenCalledTimes(1);

    let blobErr: unknown;
    http.get('/api/users/1/avatar', { responseType: 'blob' }).subscribe({
      error: (err: unknown) => {
        blobErr = err;
      },
    });

    httpTesting
      .expectOne('/api/users/1/avatar')
      .flush(new Blob(), { status: 503, statusText: 'Service Unavailable' });

    expect(blobErr).toBeInstanceOf(HttpErrorResponse);
    expect(notifications.notifications()).toHaveLength(0);
    expect(consoleErrorSpy).toHaveBeenCalledTimes(2);
  });
});
