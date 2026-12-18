import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { extractApiError, extractApiErrorMessage } from './api-error';

describe('api-error', () => {
  const fallback = 'Something went wrong.';

  it('extracts RFC 9457 ProblemDetails detail, errorCode, errorId, and traceId for 4xx errors', () => {
    const err = new HttpErrorResponse({
      status: 409,
      error: {
        title: 'Conflict',
        detail: 'An account with this email already exists.',
        status: 409,
        errorCode: 'conflict',
        errorId: 'err-123',
        traceId: 'trace-456',
      },
    });

    const parsed = extractApiError(err, fallback);
    expect(parsed).toEqual({
      message: 'An account with this email already exists.',
      errorCode: 'conflict',
      errorId: 'err-123',
      traceId: 'trace-456',
      status: 409,
      isServerError: false,
    });
  });

  it('falls back to ProblemDetails title when detail is omitted', () => {
    const err = new HttpErrorResponse({
      status: 403,
      error: {
        title: 'Forbidden',
        status: 403,
        errorCode: 'forbidden',
      },
    });

    expect(extractApiErrorMessage(err, fallback)).toBe('Forbidden');
  });

  it('extracts ValidationProblemDetails errors map and marks isServerError false', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: {
        title: 'Validation failed',
        status: 400,
        errorCode: 'validation_error',
        errorId: 'err-val-1',
        traceId: 'trace-val-1',
        errors: {
          Email: ['A valid email address is required.'],
          Name: ['Name is required.'],
        },
      },
    });

    const parsed = extractApiError(err, fallback);
    expect(parsed.isServerError).toBe(false);
    expect(parsed.errorCode).toBe('validation_error');
    expect(parsed.validationErrors).toEqual({
      Email: ['A valid email address is required.'],
      Name: ['Name is required.'],
    });
    expect(parsed.message).toContain('A valid email address is required.');
    expect(parsed.message).toContain('Name is required.');
  });

  it('handles 5xx ProblemDetails without leaking internal detail and appends Reference errorId', () => {
    const err = new HttpErrorResponse({
      status: 503,
      error: {
        title: 'Storage service unavailable',
        detail: 'Internal raw exception should not be surfaced if replaced by fallback',
        status: 503,
        errorCode: 'storage_unavailable',
        errorId: '8d3c2f10-1234-4567-890a-bcdef0123456',
        traceId: 'trace-503',
      },
    });

    const parsed = extractApiError(err, fallback);
    expect(parsed).toEqual({
      message: `${fallback} Reference: 8d3c2f10-1234-4567-890a-bcdef0123456`,
      errorCode: 'storage_unavailable',
      errorId: '8d3c2f10-1234-4567-890a-bcdef0123456',
      traceId: 'trace-503',
      status: 503,
      isServerError: true,
    });
  });

  it('does not leak legacy plain-string 5xx error bodies', () => {
    const err = new HttpErrorResponse({
      status: 500,
      error: 'An error occurred while uploading: NpgsqlException Password=secret',
    });

    const parsed = extractApiError(err, fallback);
    expect(parsed.isServerError).toBe(true);
    expect(parsed.message).toBe(fallback);
  });

  it('supports legacy plain-string 4xx responses', () => {
    const err = new HttpErrorResponse({
      status: 400,
      error: 'Current password is incorrect.',
    });

    expect(extractApiError(err, fallback)).toEqual({
      message: 'Current password is incorrect.',
      status: 400,
      isServerError: false,
    });
  });

  it('handles network failures (status 0) and non-HTTP errors with fallback', () => {
    const networkErr = new HttpErrorResponse({ status: 0, error: new ProgressEvent('error') });
    expect(extractApiError(networkErr, fallback)).toEqual({
      message: fallback,
      status: 0,
      isServerError: false,
    });

    expect(extractApiError(new Error('boom'), fallback)).toEqual({
      message: fallback,
      isServerError: false,
    });
  });
});
