import { Page } from '@playwright/test';

export const user = {
  id: 'student', roles: ['Student'], activeTargetLanguage: 'es', uiLocale: 'uk',
  displayName: 'Учень', onboardingCompleted: true, entitlements: { 'mobile.offline': true },
};

export function course(id: string) {
  return {
    id, slug: id, title: `Spanish ${id}`, summary: 'A course', targetLanguage: 'es',
    levelScale: 'CEFR', levelCode: 'A1', instructionLocale: 'uk', moduleCount: 1, lessonCount: 1,
  };
}

export function manifest(id: string, contentJson: string | null = null) {
  const { slug, title, ...rest } = course(id);
  return {
    ...rest, courseId: id, courseSlug: slug, courseTitle: title, manifestVersion: 1,
    generatedAtUtc: new Date().toISOString(), checksumSha256: id,
    lessons: [{
      lessonId: 'l-' + id, slug: 'first', title: 'First lesson', moduleId: 'module-' + id,
      moduleTitle: 'Module', modulePosition: 1, lessonPosition: 1, revisionNumber: 1,
      summary: '', theoryText: '', examplesText: '', contentJson,
    }],
  };
}

export async function seedDownloads(page: Page, contentJson: string | null = null) {
  await page.goto('/i18n/uk.json');
  const packages = ['c1', 'c13'].map(id => ({
    storageKey: user.id + ':' + id, userId: user.id, courseId: id,
    downloadedAtUtc: new Date(0).toISOString(), manifest: manifest(id, contentJson),
  }));
  await page.evaluate(rows => new Promise<void>((resolve, reject) => {
    const open = indexedDB.open('langlab_offline_v1', 2);
    open.onerror = () => reject(open.error);
    open.onupgradeneeded = () => {
      const db = open.result;
      db.createObjectStore('packages', { keyPath: 'storageKey' }).createIndex('byUser', 'userId');
      db.createObjectStore('pendingActions', { keyPath: 'clientEventId' }).createIndex('byUser', 'userId');
      db.createObjectStore('cabinetCache', { keyPath: 'key' });
    };
    open.onsuccess = () => {
      const db = open.result;
      const tx = db.transaction('packages', 'readwrite');
      for (const row of rows) tx.objectStore('packages').put(row);
      tx.oncomplete = () => { db.close(); resolve(); };
      tx.onabort = () => reject(tx.error);
    };
  }), packages);
}
