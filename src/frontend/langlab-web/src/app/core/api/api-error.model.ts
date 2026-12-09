import { HttpErrorResponse } from '@angular/common/http';
import { HTTP_HEADERS, HttpStatus } from '../constants/app.constants';

export enum ApiErrorKind {
  Network = 'network',
  Validation = 'validation',
  Unauthorized = 'unauthorized',
  Forbidden = 'forbidden',
  NotFound = 'not_found',
  Conflict = 'conflict',
  RateLimited = 'rate_limited',
  Server = 'server',
  Unknown = 'unknown',
}

export interface ProblemDetailsDto {
  readonly type?: string;
  readonly title?: string;
  readonly status?: number;
  readonly detail?: string;
  readonly code?: string;
  readonly traceId?: string;
  readonly errors?: Readonly<Record<string, readonly string[]>>;
}

export interface ApiError {
  readonly kind: ApiErrorKind;
  readonly status: number;
  readonly title: string;
  readonly detail: string;
  readonly code: string | null;
  readonly traceId: string | null;
  readonly fieldErrors: Readonly<Record<string, readonly string[]>>;
  readonly retryAfterSeconds: number | null;
}

export function isApiError(error: unknown): error is ApiError {
  return typeof error === 'object' && error !== null && 'kind' in error && 'fieldErrors' in error;
}

/**
 * Extracts a user-facing error message from an interceptor-normalized ApiError,
 * a raw HttpErrorResponse, or a standard Error, falling back to `fallback`.
 */
export function extractApiError(error: unknown, fallback: string): string {
  if (isApiError(error)) {
    return error.detail || error.title || fallback;
  }

  if (error instanceof HttpErrorResponse) {
    const problem = parseProblemDetails(error.error);
    return problem?.detail || problem?.title || error.message || fallback;
  }

  if (error instanceof Error && error.message) {
    return error.message;
  }

  return fallback;
}

export function normalizeHttpError(error: unknown): ApiError {
  if (isApiError(error)) {
    return error;
  }

  if (!(error instanceof HttpErrorResponse)) {
    return {
      kind: ApiErrorKind.Unknown,
      status: HttpStatus.NetworkError,
      title: 'Unexpected error',
      detail: error instanceof Error ? error.message : 'An unexpected error occurred.',
      code: null,
      traceId: null,
      fieldErrors: {},
      retryAfterSeconds: null,
    };
  }

  if (error.status === HttpStatus.NetworkError) {
    return {
      kind: ApiErrorKind.Network,
      status: HttpStatus.NetworkError,
      title: 'Network error',
      detail: 'Unable to reach the server. Check your connection and try again.',
      code: null,
      traceId: null,
      fieldErrors: {},
      retryAfterSeconds: null,
    };
  }

  const problem = parseProblemDetails(error.error);
  const retryAfterHeader = error.headers?.get(HTTP_HEADERS.retryAfter);
  const parsedRetryAfter = retryAfterHeader ? Number.parseInt(retryAfterHeader, 10) : Number.NaN;

  return {
    kind: mapStatusToKind(error.status),
    status: error.status,
    title: problem?.title ?? error.statusText ?? 'Request failed',
    detail: problem?.detail ?? error.message,
    code: problem?.code ?? null,
    traceId: problem?.traceId ?? null,
    fieldErrors: problem?.errors ?? {},
    retryAfterSeconds: Number.isFinite(parsedRetryAfter) ? parsedRetryAfter : null,
  };
}

function parseProblemDetails(payload: unknown): ProblemDetailsDto | null {
  if (typeof payload !== 'object' || payload === null) {
    return null;
  }

  return payload as ProblemDetailsDto;
}

function mapStatusToKind(status: number): ApiErrorKind {
  switch (status) {
    case HttpStatus.BadRequest:
      return ApiErrorKind.Validation;
    case HttpStatus.Unauthorized:
      return ApiErrorKind.Unauthorized;
    case HttpStatus.Forbidden:
      return ApiErrorKind.Forbidden;
    case HttpStatus.NotFound:
      return ApiErrorKind.NotFound;
    case HttpStatus.Conflict:
      return ApiErrorKind.Conflict;
    case HttpStatus.TooManyRequests:
      return ApiErrorKind.RateLimited;
    default:
      return status >= HttpStatus.InternalServerError ? ApiErrorKind.Server : ApiErrorKind.Unknown;
  }
}
