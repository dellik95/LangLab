import { expect, test, type Page } from '@playwright/test';
import { user } from './catalog-fixture';
import { learningOptions } from './learning-options';

async function speakingApi(page: Page) {
  const student = { ...user, planCode: 'pro', entitlements: { 'ai.pronunciation': true } };
  const path = '/api/ai/speech-attempts';
  const unexpected: string[] = [];
  await page.route('**/api/**', route => {
    const url = new URL(route.request().url());
    const respond = (json: unknown) => route.fulfill({ json });
    switch (url.pathname) {
      case '/api/auth/refresh':
        return respond({ user: student, accessToken: 'test', expiresAtUtc: '2099-01-01T00:00:00Z' });
      case '/api/me/translations': return respond([]);
      case '/api/me/rewards/summary': return respond({ targetLanguage: 'es', totalXp: 0 });
      case '/api/me': return respond(student);
      case '/api/languages/options': return respond(learningOptions);
      case '/api/ai/quota': return respond(null);
      case path + '/prompts':
        return respond([{ id: 'one', targetLanguage: 'es', levelCode: 'A1', targetText: 'Gracias', translation: 'Дякую' }]);
      case path:
        if (route.request().method() === 'GET') return respond([]);
    }
    unexpected.push(url.pathname);
    return route.fulfill({ status: 404, json: {} });
  });
  return unexpected;
}

test.use({
  channel: 'chromium',
  launchOptions: { args: ['--use-fake-device-for-media-stream'] },
  permissions: [],
});

test('Chromium denial announces the fallback and allows typing without any recording', async ({ page }) => {
  const unexpected = await speakingApi(page);
  await page.goto('/app/ai/speaking');
  await page.getByRole('checkbox', { name: /Згода на обробку голосу/ }).press('Space');
  const start = page.getByRole('button', { name: /Записати голос/ });
  await expect(start).toBeEnabled();
  await start.press('Enter');
  await expect(page.getByRole('alert')).toContainText('Немає доступу до мікрофона');
  await expect(page.locator('audio[src^="blob:"]')).toHaveCount(0);
  const fallback = page.locator('#speaking-text-fallback');
  await fallback.fill('Gracias');
  await expect(page.locator('form:has(#speaking-text-fallback) button[type=submit]')).toBeEnabled();
  expect(unexpected).toEqual([]);
});

test('Chromium records playable audio only with consent and stops tracks when leaving', async ({ page }) => {
  const unexpected = await speakingApi(page);
  await page.context().grantPermissions(['microphone']);
  await page.addInitScript(() => {
    const tracks: MediaStreamTrack[] = [];
    const open = navigator.mediaDevices.getUserMedia.bind(navigator.mediaDevices);
    navigator.mediaDevices.getUserMedia = async constraints => {
      const stream = await open(constraints);
      tracks.push(...stream.getTracks());
      return stream;
    };
    Object.assign(window, { recordedTracks: tracks });
  });
  const states = () => page.evaluate(() =>
    (window as Window & { recordedTracks?: MediaStreamTrack[] }).recordedTracks?.map(track => track.readyState));
  await page.goto('/app/ai/speaking');
  const consent = page.getByRole('checkbox', { name: /Згода на обробку голосу/ });
  const start = page.getByRole('button', { name: /Записати голос/ });
  await expect(start).toBeDisabled();
  await consent.press('Space');
  await start.click();
  await expect.poll(states).toEqual(['live']);
  await page.getByRole('button', { name: /Зупинити запис.*[1-9][0-9]*s/ }).click();
  const audio = page.locator('audio[src^="blob:"]');
  await expect(audio).toBeVisible();
  expect(await audio.evaluate(async element => {
    const recording = await (await fetch((element as HTMLAudioElement).src)).blob();
    return recording.size > 0 && recording.type.startsWith('audio/') &&
      !!(element as HTMLAudioElement).canPlayType(recording.type);
  })).toBe(true);
  await expect.poll(states).toEqual(['ended']);
  await consent.press('Space');
  await expect(audio).toHaveCount(0);
  await consent.press('Space');
  await start.click();
  await expect.poll(states).toEqual(['ended', 'live']);
  await page.locator('ll-ai-tools-nav').getByRole('link', { name: 'Перекладач' }).click();
  await expect.poll(states).toEqual(['ended', 'ended']);
  expect(unexpected).toEqual([]);
});
