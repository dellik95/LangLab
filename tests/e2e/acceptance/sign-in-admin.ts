import { expect, type Page } from '@playwright/test';

export async function signInAdmin(page: Page): Promise<void> {
  await page.goto('/auth/login');
  await page.locator('#login-email').fill(process.env['E2E_ADMIN_EMAIL'] ?? 'admin@langlab.local');
  await page.locator('#login-password').fill(process.env['E2E_ADMIN_PASSWORD'] ?? 'Admin_Dev_Pass123!');
  await page.locator('button[type="submit"]').click();
  await expect(page).not.toHaveURL(/auth\/login/);
}
