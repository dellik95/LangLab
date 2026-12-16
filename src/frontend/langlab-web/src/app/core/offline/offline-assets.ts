import { isDevMode } from '@angular/core';
import type { UiLocale } from '../i18n/i18n.store';

// Only public assets named in the worker's build manifest can be requested.
export function cacheOfflineAssets(group: UiLocale | 'learning'): void {
  if (isDevMode() || typeof navigator === 'undefined' || !navigator.serviceWorker) return;
  void navigator.serviceWorker.ready.then(registration => {
    registration.active?.postMessage({ type: 'cache-assets', group });
  }).catch(() => undefined);
}
