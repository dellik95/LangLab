import { defineConfig } from '@playwright/test';
import base from './playwright.config';

const url = new URL('http://127.0.0.1:4173');

export default defineConfig(base, {
  testMatch: ['**/mocked/**/*.spec.ts', '**/a11y/wcag-aa.spec.ts'],
  fullyParallel: true,
  retries: 0,
  use: { baseURL: url.origin, serviceWorkers: 'block' },
  webServer: {
    command: `npm run preview -- --port ${url.port}`,
    cwd: '../../src/frontend/langlab-web',
    url: url.origin,
    reuseExistingServer: false,
  },
});
