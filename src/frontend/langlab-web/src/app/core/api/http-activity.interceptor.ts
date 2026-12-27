import { HttpContextToken, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { HttpActivityStore } from './http-activity.store';

export const HTTP_ACTIVITY_LABEL = new HttpContextToken<string | null>(() => null);
export const SKIP_HTTP_ACTIVITY = new HttpContextToken<boolean>(() => false);

const TRACKED_API_PREFIX = '/api/';

export const httpActivityInterceptor: HttpInterceptorFn = (req, next) => {
  if (req.context.get(SKIP_HTTP_ACTIVITY) || !isTrackedApiRequest(req.url)) {
    return next(req);
  }

  const store = inject(HttpActivityStore);
  const customLabel = req.context.get(HTTP_ACTIVITY_LABEL);
  const finish = store.trackStart(req.method, req.url, customLabel);
  return next(req).pipe(finalize(finish));
};

function isTrackedApiRequest(url: string): boolean {
  if (url.startsWith(TRACKED_API_PREFIX)) return true;
  return url.includes(TRACKED_API_PREFIX);
}
