import { defineConfig } from '@playwright/test';
import base from './playwright.config';

export default defineConfig(base, {
  testMatch: '**/*.perf.ts',
  workers: 1,
  retries: 0,
  reporter: 'list',
  use: { serviceWorkers: 'block' },
});
