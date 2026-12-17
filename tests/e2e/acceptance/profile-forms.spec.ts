import { expect, test } from '@playwright/test';
import { signInAdmin } from './sign-in-admin';

test.beforeEach(async ({ page }) => {
  await signInAdmin(page);
});

test('profile submits once on Enter and retains the second draft after a stale save', async ({ page }) => {
  const other = await page.context().newPage();
  const name = page.locator('#prof-name');
  const draft = other.locator('#prof-name');
  for (const tab of [page, other]) {
    await tab.goto('/app/profile');
    await expect(tab.locator('#prof-name')).toBeVisible();
  }
  const original = await name.inputValue();
  const updated = original === 'Learner A' ? 'Learner C' : 'Learner A';
  const save = async (tab: typeof page) => {
    const response = tab.waitForResponse(item =>
      item.url().endsWith('/api/me/profile') && item.request().method() === 'PATCH');
    await tab.locator('#prof-name').press('Enter');
    return (await response).status();
  };
  let patches = 0;
  page.on('request', request => {
    if (request.url().endsWith('/api/me/profile') && request.method() === 'PATCH') patches++;
  });
  await name.fill(updated);
  expect(await save(page)).toBe(200);
  try {
    await expect(page.getByText('Зміни збережено.', { exact: true })).toBeVisible();
    expect(patches).toBe(1);
    await draft.fill('Learner B');
    expect(await save(other)).toBe(409);
    await expect(draft).toHaveValue('Learner B');
    await other.getByRole('button', { name: /Оновити дані й залишити/ }).click();
    await expect(draft).toHaveValue('Learner B');
    await other.getByRole('button', { name: 'Скасувати', exact: true }).click();
    await expect(draft).toHaveValue(updated);
  } finally {
    await other.close();
    await name.fill(original);
    expect(await save(page)).toBe(200);
  }
});

test('reminders guard stale writes, preserve drafts across tabs and allow cancel', async ({ page }) => {
  const other = await page.context().newPage();
  const url = '/app/profile?tab=notifications';
  for (const tab of [page, other]) {
    await tab.goto(url);
    await expect(tab.locator('#rem-preferredLocalTime')).toBeVisible();
  }
  const time = page.locator('#rem-preferredLocalTime');
  const original = await time.inputValue();
  const next = original === '13:10' ? '13:20' : '13:10';
  const save = (tab: typeof page) => tab.locator('ll-profile-notifications-tab button[type=submit]');
  const quiet = other.locator('#rem-quietHoursStart');
  const previous = await quiet.inputValue();
  const changed = previous === '21:00' ? '21:30' : '21:00';
  await quiet.fill(changed);
  const reminders = other.getByRole('tab', { name: 'Нагадування' });
  await reminders.press('Home');
  await other.getByRole('tab').first().press('ArrowRight');
  await reminders.click();
  await expect(quiet).toHaveValue(changed);
  await time.fill(next);
  await save(page).click();
  await expect(save(page)).toBeDisabled();
  await expect(page.getByText('Налаштування нагадувань збережено.')).toBeVisible();
  const stale = other.waitForResponse(response => response.url().endsWith('/api/me/reminders') && response.request().method() === 'PUT');
  await save(other).click();
  expect((await stale).status()).toBe(409);
  await expect(quiet).toHaveValue(changed);
  await other.getByRole('button', { name: /Оновити дані й залишити/ }).click();
  await expect(other.locator('#rem-preferredLocalTime')).toHaveValue(next);
  await expect(quiet).toHaveValue(changed);
  await other.getByRole('button', { name: 'Скасувати', exact: true }).click();
  await expect(quiet).toHaveValue(previous);
  await other.close();
  await time.fill(original);
  await save(page).click();
  await expect(save(page)).toBeDisabled();
});

for (const theme of ['Light', 'Dark']) {
  test('keyboard dialog, Escape and focus return at 320px in ' + theme, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.setViewportSize({ width: 320, height: 640 });
    await page.goto('/app/vocabulary');
    const trigger = page.getByRole('button', { name: 'Додати слово', exact: true }).first();
    await expect(trigger).toBeVisible();
    await page.evaluate(value => document.documentElement.setAttribute('data-theme', value), theme.toLowerCase());
    await trigger.focus();
    await page.keyboard.press('Enter');
    const dialog = page.getByRole('dialog');
    await expect(dialog).toHaveAccessibleName(/.+/);
    await expect(page.locator('html')).toHaveAttribute('data-theme', theme.toLowerCase());
    await page.setViewportSize({ width: 320, height: 360 });
    await page.keyboard.press('Tab');
    await expect(dialog.locator(':focus')).toHaveCount(1);
    expect(await dialog.evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
    await page.keyboard.press('Escape');
    await expect(dialog).toBeHidden();
    await expect(trigger).toBeFocused();
  });
}

for (const path of ['/app/profile', '/admin/courses']) {
  test('keyboard access to the page and mobile drawer on ' + path, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.goto(path);
    await expect(page.locator('#app-sidebar-nav')).toBeVisible();
    await page.keyboard.press('Tab');
    const skip = page.locator('a[href="#main-content"]');
    await expect(skip).toBeFocused();
    await expect(skip).toHaveCSS('outline-style', 'solid');
    await page.keyboard.press('Enter');
    await expect(page.locator('#main-content')).toBeFocused();
    expect(new URL(page.url()).pathname).toBe(path);

    await page.setViewportSize({ width: 360, height: 480 });
    const toggle = page.locator('[aria-controls="app-sidebar-nav"]');
    await toggle.press('Enter');
    const drawer = page.locator('#app-sidebar-nav');
    await expect(drawer.locator(':focus')).toHaveCount(1);
    const first = drawer.getByRole('link').first();
    await first.press('Shift+Tab');
    await expect(drawer.locator(':focus')).toHaveCount(1);
    await page.keyboard.press('Tab');
    await expect(first).toBeFocused();
    await page.keyboard.press('Escape');
    await expect(toggle).toBeFocused();
    await expect(drawer).toBeHidden();
    await toggle.press('Enter');
    await expect(toggle).toHaveAttribute('aria-expanded', 'true');
    await page.setViewportSize({ width: 1280, height: 800 });
    await expect(toggle).toHaveAttribute('aria-expanded', 'false');
    await expect(drawer).toBeVisible();
  });
}
