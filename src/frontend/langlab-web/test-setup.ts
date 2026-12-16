import { STORAGE_KEYS } from './src/app/core/constants/app.constants';

// Vitest may reuse the same browser environment across specs in a worker.
beforeEach(() => {
  localStorage.removeItem(STORAGE_KEYS.uiLocale);
  document.documentElement.removeAttribute('lang');
});
