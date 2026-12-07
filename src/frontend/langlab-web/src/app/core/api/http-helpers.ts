import { HttpParams } from '@angular/common/http';

export interface PagedResult<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

/**
 * Builds an Angular HttpParams object skipping null, undefined, and empty string entries.
 */
export function toHttpParams(
  entries: Readonly<Record<string, string | number | boolean | null | undefined>>,
): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(entries)) {
    if (value === null || value === undefined) {
      continue;
    }
    const serialized = typeof value === 'string' ? value.trim() : String(value);
    if (serialized.length === 0) {
      continue;
    }
    params = params.set(key, serialized);
  }
  return params;
}
