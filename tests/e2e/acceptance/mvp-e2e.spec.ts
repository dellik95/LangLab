import { expect, test } from '@playwright/test';

const API_URL = process.env['E2E_API_URL'] ?? 'http://localhost:5080';
const MAILPIT_URL = process.env['MAILPIT_URL'] ?? 'http://localhost:8025';
const ADMIN_EMAIL = process.env['E2E_ADMIN_EMAIL'] ?? 'admin@langlab.local';
const ADMIN_PASSWORD = process.env['E2E_ADMIN_PASSWORD'] ?? 'Admin_Dev_Pass123!';

interface MailpitMessageSummary {
  ID: string;
  Subject: string;
  To: Array<{ Address: string }>;
}

async function waitForMailpitMessage(recipientEmail: string, previousId?: string, timeoutMs = 20_000): Promise<{ id: string; subject: string; text: string; html: string }> {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    const listRes = await fetch(`${MAILPIT_URL}/api/v1/messages?limit=50`);
    if (listRes.ok) {
      const payload = (await listRes.json()) as { messages?: MailpitMessageSummary[] };
      const match = (payload.messages ?? []).find((m) =>
        m.ID !== previousId && m.To.some((t) => t.Address.toLowerCase() === recipientEmail.toLowerCase()),
      );
      if (match) {
        const msgRes = await fetch(`${MAILPIT_URL}/api/v1/message/${match.ID}`);
        if (msgRes.ok) {
          const detail = (await msgRes.json()) as { Subject?: string; Text?: string; HTML?: string };
          return {
            id: match.ID,
            subject: detail.Subject ?? '',
            text: detail.Text ?? '',
            html: detail.HTML ?? '',
          };
        }
      }
    }
    await new Promise((resolve) => setTimeout(resolve, 500));
  }
  throw new Error(`Timed out waiting for Mailpit email to ${recipientEmail}`);
}

function extractTokenFromBody(body: string, paramName = 'token'): string {
  const regex = new RegExp(`${paramName}=([A-Za-z0-9_\\-.%]+)`);
  const match = body.match(regex);
  if (!match) {
    throw new Error(`Could not extract '${paramName}' from email body: ${body.slice(0, 300)}`);
  }
  return decodeURIComponent(match[1]);
}

test.describe('LangLab First MVP End-to-End Acceptance (#83 D04)', () => {
  test('Full Admin + Student lifecycle across SQL Server, Mailpit, API, and Angular SPA', async ({ page, request }) => {
    test.setTimeout(180_000);
    const suffix = Date.now().toString(36);
    const courseSlug = `es-e2e-${suffix}`;
    const studentEmail = `student-${suffix}@langlab.test`;
    const initialPassword = 'StudentPass123!';
    const resetPassword = 'NewStudentPass456!';

    // 1. Health checks & active language registry
    expect((await request.get(`${API_URL}/health/live`)).status()).toBe(200);
    expect((await request.get(`${API_URL}/health/ready`)).status()).toBe(200);

    const langsRes = await request.get(`${API_URL}/api/languages`);
    expect(langsRes.status()).toBe(200);
    const langs = (await langsRes.json()) as Array<{ code: string; specialChars: string[] }>;
    expect(langs.some((l) => l.code === 'es' && l.specialChars.includes('ñ'))).toBe(true);

    // 2. Admin login & course authoring + publication visibility
    const adminLoginRes = await request.post(`${API_URL}/api/auth/login`, {
      data: { email: ADMIN_EMAIL, password: ADMIN_PASSWORD },
    });
    expect(adminLoginRes.status()).toBe(200);
    const adminAuth = (await adminLoginRes.json()) as { accessToken: string };
    const adminHeaders = { Authorization: `Bearer ${adminAuth.accessToken}` };

    const createCourseRes = await request.post(`${API_URL}/api/admin/courses`, {
      headers: adminHeaders,
      data: {
        slug: courseSlug,
        targetLanguage: 'es',
        instructionLocale: 'uk',
        levelScale: 'CEFR',
        levelCode: 'A1',
        title: `Іспанська E2E ${suffix}`,
        summary: 'Курс перевірки повного циклу MVP.',
      },
    });
    expect(createCourseRes.status()).toBe(201);
    const course = (await createCourseRes.json()) as { id: string; version: number };

    // Draft course must NOT be visible in public API
    expect((await request.get(`${API_URL}/api/courses/${courseSlug}`)).status()).toBe(404);

    // Create & publish module
    const createModRes = await request.post(`${API_URL}/api/admin/courses/${course.id}/modules`, {
      headers: adminHeaders,
      data: { title: 'Модуль 1: Привітання', summary: 'Перші діалоги' },
    });
    expect(createModRes.status()).toBe(201);
    const mod = (await createModRes.json()) as { id: string; version: number };

    const pubModRes = await request.put(`${API_URL}/api/admin/modules/${mod.id}`, {
      headers: adminHeaders,
      data: { title: 'Модуль 1: Привітання', summary: 'Перші діалоги', status: 'Published', expectedVersion: mod.version },
    });
    expect(pubModRes.status()).toBe(200);

    // Create 1 published lesson + 1 draft lesson
    const createPubLessonRes = await request.post(`${API_URL}/api/admin/modules/${mod.id}/lessons`, {
      headers: adminHeaders,
      data: {
        slug: 'hola-espanol',
        title: 'Знайомство іспанською',
        summary: 'Базові привітання',
        theoryText: 'В іспанській мові питання починається з перевернутого знака питання ¿.',
        examplesText: '¡Hola! ¿Cómo te llamas?\nMe llamo Sofía y estudio español en España.',
      },
    });
    expect(createPubLessonRes.status()).toBe(201);
    const pubLesson = (await createPubLessonRes.json()) as { id: string; version: number };

    expect(
      (
        await request.put(`${API_URL}/api/admin/lessons/${pubLesson.id}`, {
          headers: adminHeaders,
          data: {
            title: 'Знайомство іспанською',
            summary: `Базові привітання primos${suffix}`,
            theoryText: 'В іспанській мові питання починається з перевернутого знака питання ¿.',
            examplesText: '¡Hola! ¿Cómo te llamas?\nMe llamo Sofía y estudio español en España.',
            position: 1,
            status: 'Published',
            expectedVersion: pubLesson.version,
          },
        })
      ).status(),
    ).toBe(200);

    const createDraftLessonRes = await request.post(`${API_URL}/api/admin/modules/${mod.id}/lessons`, {
      headers: adminHeaders,
      data: {
        slug: 'draft-secret-lesson',
        title: 'Прихована чернетка',
        summary: 'Не має бути в каталозі',
        theoryText: 'Чернетка теорії',
        examplesText: 'Borrador secreto',
      },
    });
    expect(createDraftLessonRes.status()).toBe(201);
    const draftLesson = (await createDraftLessonRes.json()) as { id: string };

    // Publish the course
    const pubCourseRes = await request.patch(`${API_URL}/api/admin/courses/${course.id}/status`, {
      headers: adminHeaders,
      data: { targetStatus: 'Published', expectedVersion: course.version },
    });
    expect(pubCourseRes.status()).toBe(200);

    // Public syllabus shows ONLY the published lesson, NEVER the draft lesson
    const publicDetailRes = await request.get(`${API_URL}/api/courses/${courseSlug}`);
    expect(publicDetailRes.status()).toBe(200);
    const publicDetail = (await publicDetailRes.json()) as {
      modules: Array<{ lessons: Array<{ id: string; slug: string }> }>;
    };
    const visibleLessonIds = publicDetail.modules.flatMap((m) => m.lessons.map((l) => l.id));
    expect(visibleLessonIds).toContain(pubLesson.id);
    expect(visibleLessonIds).not.toContain(draftLesson.id);

    // 3. Student registers in the Angular SPA with mandatory GDPR consent
    await page.goto('/auth/register', { waitUntil: 'networkidle' });
    await page.fill('#reg-name', 'Olena Test');
    await page.fill('#reg-email', studentEmail);
    await page.fill('#reg-password', initialPassword);
    await page.fill('#reg-confirm-password', initialPassword);
    await page.locator('#reg-consent').press('Space');
    await expect(page.locator('#reg-consent')).toBeChecked();
    await page.click('button[type="submit"]');

    await expect(page.getByText(studentEmail)).toBeVisible();

    // 4. Retrieve activation token from Mailpit and activate via SPA
    const activationMail = await waitForMailpitMessage(studentEmail);
    const activationToken = extractTokenFromBody(activationMail.html || activationMail.text);

    await page.goto(`/auth/verify-email?token=${encodeURIComponent(activationToken)}`, {
      waitUntil: 'networkidle',
    });
    await expect(page.locator('a[href="/auth/login"]').first()).toBeVisible();

    // 5. Log in as Student via SPA
    await page.goto('/auth/login', { waitUntil: 'networkidle' });
    await page.fill('#login-email', studentEmail);
    await page.fill('#login-password', initialPassword);
    await page.click('button[type="submit"]');
    await page.waitForURL('**/app**');

    // 6. Browse cabinet catalog -> open published course -> open published lesson
    await page.goto(`/app/courses/${courseSlug}`, { waitUntil: 'networkidle' });
    await expect(page.getByRole('heading', { name: `Іспанська E2E ${suffix}` })).toBeVisible();
    await expect(page.getByText('Прихована чернетка')).toHaveCount(0);

    await page.getByRole('link', { name: 'Читати урок', exact: true }).click();
    await page.waitForURL(`**/app/lessons/${pubLesson.id}`);

    // Verify Spanish lang="es" target text and interactive char palette
    const spanishExample = page.locator('[lang="es"]').filter({ hasText: '¡Hola!' }).first();
    await expect(spanishExample).toBeVisible();
    await expect(spanishExample).toContainText('¡Hola!');

    const practiceInput = page.locator('#lesson-practice-input');
    await practiceInput.fill('Espa');
    await page.getByRole('button', { name: 'ñ', exact: true }).click();
    await expect(practiceInput).toHaveValue('Españ');

    // 7. Verify Student RBAC (403 on admin API + 404 on draft lesson) + Lesson Progress Persistence + Speech API
    const studentLoginApi = await request.post(`${API_URL}/api/auth/login`, {
      data: { email: studentEmail, password: initialPassword },
    });
    expect(studentLoginApi.status()).toBe(200);
    const studentToken = ((await studentLoginApi.json()) as { accessToken: string }).accessToken;
    const studentHeaders = { Authorization: `Bearer ${studentToken}` };

    expect((await request.get(`${API_URL}/api/admin/users`, { headers: studentHeaders })).status()).toBe(403);
    expect((await request.get(`${API_URL}/api/lessons/${draftLesson.id}`, { headers: studentHeaders })).status()).toBe(404);

    await test.step('knowledge follows editor changes and links to the current lesson for Free', async () => {
      const report = API_URL + '/api/admin/ai/knowledge/report';
      expect((await request.get(report, { headers: studentHeaders })).status()).toBe(403);
      expect((await request.get(report, { headers: adminHeaders })).status()).toBe(200);
      const search = async (query: string) => {
        const response = await request.get(API_URL + '/api/ai/knowledge/search', {
          headers: studentHeaders, params: { query, targetLanguage: 'es' },
        });
        expect(response.ok()).toBeTruthy();
        return (await response.json() as { lessonId: string }[]).map(hit => hit.lessonId);
      };
      const awaitIndexed = (query: string) =>
        expect.poll(() => search(query), { timeout: 75_000, intervals: [1000, 3000] }).toEqual([pubLesson.id]);
      await awaitIndexed(`primos${suffix}`);
      const endpoint = API_URL + '/api/admin/lessons/' + pubLesson.id;
      const current = await request.get(endpoint, { headers: adminHeaders });
      expect(current.ok()).toBeTruthy();
      const { version } = await current.json();
      const term = `saludos${suffix}`;
      const edit = await request.put(endpoint, {
        headers: adminHeaders,
        data: {
          title: 'Знайомство іспанською', summary: term, theoryText: 'Привітання іспанською',
          examplesText: '¡Hola! ¿Cómo te llamas?', position: 1, status: 'Published', expectedVersion: version,
        },
      });
      expect(edit.status()).toBe(200);
      expect(await search(`primos${suffix}`)).toEqual([]);
      await awaitIndexed(term);
      await page.goto('/app/ai-tutor');
      const panel = page.locator('ll-ai-rag-workflow-panel');
      await panel.locator('input').fill(term);
      await panel.locator('ll-button button').click();
      const citation = panel.locator(`a[href="/app/lessons/${pubLesson.id}"]`);
      await expect(citation).toHaveCount(1);
      await citation.click();
      await page.waitForURL(`**/app/lessons/${pubLesson.id}`);
      await expect(page.getByText('¡Hola! ¿Cómo te llamas?', { exact: false }).first()).toBeVisible();
    });

    // Two tabs may finish the same lesson before either has received a response.
    const progressUrl = `${API_URL}/api/lessons/${pubLesson.id}/progress`;
    const completion = {
      eventId: `completion-${suffix}`,
      progressPercent: 100,
      isCompleted: true,
      activeDurationSec: 30,
      stateJson: '{"completedSections":["sec-1"]}',
    };
    const complete = () => request.put(progressUrl, { headers: studentHeaders, data: completion });
    const results = await Promise.all([complete(), complete()]);
    expect(results.map(response => response.status())).toEqual([200, 200]);
    expect((await complete()).status()).toBe(200);
    const changed = await request.put(progressUrl, {
      headers: studentHeaders,
      data: { ...completion, activeDurationSec: 60 },
    });
    expect(changed.status()).toBe(409);

    const courseProgRes = await request.get(`${API_URL}/api/courses/${courseSlug}/progress`, {
      headers: studentHeaders,
    });
    expect(courseProgRes.status()).toBe(200);
    const courseProg = (await courseProgRes.json()) as { completedLessons: number; progressPercent: number };
    expect(courseProg.completedLessons).toBe(1);
    expect(courseProg.progressPercent).toBe(100);

    // Speech voices endpoint responds cleanly for authenticated student
    const voicesRes = await request.get(`${API_URL}/api/speech/voices`, { headers: studentHeaders });
    expect(voicesRes.status()).toBe(200);

    // 8. Password recovery via Mailpit -> revokes old token & allows login with new password
    expect(
      (
        await request.post(`${API_URL}/api/auth/forgot-password`, {
          data: { email: studentEmail },
        })
      ).status(),
    ).toBe(202);

    const resetMail = await waitForMailpitMessage(studentEmail, activationMail.id);
    const resetToken = extractTokenFromBody(resetMail.html || resetMail.text);

    expect(
      (
        await request.post(`${API_URL}/api/auth/reset-password`, {
          data: { token: resetToken, newPassword: resetPassword },
        })
      ).status(),
    ).toBe(200);

    // Old JWT must now be rejected (CredentialsVersion incremented!)
    expect((await request.get(`${API_URL}/api/me`, { headers: studentHeaders })).status()).toBe(401);

    // New password works
    const newLoginRes = await request.post(`${API_URL}/api/auth/login`, {
      data: { email: studentEmail, password: resetPassword },
    });
    expect(newLoginRes.status()).toBe(200);
  });
});
