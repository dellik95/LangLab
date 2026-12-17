import { TeamCourses } from '../../core/teams/team-courses';
import { PublishedCoursesApiService } from '../../core/content/published-courses-api.service';
import { PublishedLessonsApiService } from '../../core/content/published-lessons-api.service';
import { LessonEditingApiService } from './courses/lesson-editing-api.service';
import { LessonRevisionsApiService } from './courses/lesson-revisions-api.service';
import { MediaApiService } from './media/media-api.service';
import { ContentOperationsApiService } from './content-ops/content-operations-api.service';
import { LessonReportsApiService } from '../../core/content/lesson-reports-api.service';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL } from '../../core/api/api-config';
import { idempotencyKeyInterceptor, localeAndAuthInterceptor, problemDetailsErrorInterceptor } from '../../core/api/api-interceptors';
import { I18nStore } from '../../core/i18n/i18n.store';
import { SessionStore } from '../../core/session/session.store';

describe('Published content and editing HTTP contracts', () => {
  const base = 'https://app.example.org/langlab';
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(withInterceptors([problemDetailsErrorInterceptor, localeAndAuthInterceptor, idempotencyKeyInterceptor])),
      provideHttpClientTesting(),
      { provide: API_BASE_URL, useValue: base },
      { provide: SessionStore, useValue: { accessToken: () => 'student' } },
      { provide: I18nStore, useValue: { locale: () => 'uk' } },
    ] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  function capture(method: string, path: string) {
    const call = http.expectOne({ method, url: base + '/api/' + path });
    expect(call.request.headers.get('Authorization')).toBe('Bearer student');
    expect(call.request.headers.get('Accept-Language')).toBe('uk');
    if (method === 'POST') expect(call.request.headers.get('Idempotency-Key')).toBeTruthy();
    return call;
  }

  it('keeps published course filters and page bounds in the query body', async () => {
    const query = { search: null, targetLanguage: 'es', instructionLocale: null, levelCode: null, page: 1, pageSize: 50 };
    const response = firstValueFrom(TestBed.inject(PublishedCoursesApiService).queryCourses(query));
    const request = capture('QUERY', 'courses');
    expect(request.request.body).toEqual(query);
    request.flush({ items: [{ id: 'one' }], totalPages: 2 });
    expect((await response).items[0].id).toBe('one');
  });

  it('loads all published pages for the team language and exposes only assignment fields', async () => {
    const courses = firstValueFrom(TestBed.inject(TeamCourses).forLanguage('fr'));
    for (const page of [1, 2]) {
      const request = capture('QUERY', 'courses');
      expect(request.request.body).toMatchObject({ page, pageSize: 50, targetLanguage: 'fr' });
      request.flush({ items: [{ id: String(page), title: 'Cours', levelCode: 'custom', summary: 'extra' }], page, totalPages: 2 });
    }
    expect(await courses).toEqual(['1', '2'].map(id => ({ id, title: 'Cours', levelCode: 'custom' })));
  });

  it('encodes lesson IDs and preserves event IDs on progress writes', async () => {
    const lessons = TestBed.inject(PublishedLessonsApiService);
    const lesson = firstValueFrom(lessons.getLesson('a/b'));
    capture('GET', 'lessons/a%2Fb').flush({ id: 'a/b' });
    expect((await lesson).id).toBe('a/b');
    const payload = { progressPercent: 70, isCompleted: false, stateJson: '{}', eventId: 'retry' };
    const saved = firstValueFrom(lessons.saveLessonProgress('a/b', payload));
    const request = capture('PUT', 'lessons/a%2Fb/progress');
    expect(request.request.body).toEqual(payload);
    expect(request.request.keepalive).toBe(true);
    request.flush({ ...payload, lessonId: 'a/b' });
    expect((await saved).lessonId).toBe('a/b');
  });

  it('keeps student reports on the student endpoint and forwards authorization failures', async () => {
    const saved = firstValueFrom(TestBed.inject(LessonReportsApiService).reportStudentLessonIssue('a/b', 'Text', 'typo'));
    const request = capture('POST', 'lessons/a%2Fb/reports');
    expect(request.request.body).toEqual({ category: 'Text', description: 'typo' });
    request.flush({ detail: 'Denied', traceId: 'trace' }, { status: 403, statusText: 'Forbidden' });
    await expect(saved).rejects.toMatchObject({ status: 403, kind: 'forbidden', traceId: 'trace', detail: 'Denied' });
  });

  it('keeps revision workflow, lesson writes and admin queries separate', async () => {
    const moved = firstValueFrom(TestBed.inject(LessonEditingApiService).moveLesson('a/b', 'unit'));
    const request = capture('POST', 'admin/lessons/a%2Fb/move');
    expect(request.request.body).toEqual({ targetModuleId: 'unit', position: null });
    request.flush({ id: 'a/b' });
    expect((await moved).id).toBe('a/b');
    const restored = firstValueFrom(TestBed.inject(LessonRevisionsApiService).restoreLessonRevision('a/b', 'v/2'));
    capture('POST', 'admin/lessons/a%2Fb/revisions/v%2F2/restore').flush({ id: 'a/b' });
    expect((await restored).id).toBe('a/b');
    const reports = firstValueFrom(TestBed.inject(ContentOperationsApiService).queryContentReports({
      status: 'Open', page: 2, pageSize: 8, targetLanguage: 'es',
    }));
    capture('GET', 'admin/content/reports?page=2&pageSize=8&status=Open&targetLanguage=es').flush({ totalCount: 9 });
    expect((await reports).totalCount).toBe(9);
    const media = firstValueFrom(TestBed.inject(MediaApiService).queryMedia({ language: 'es' }));
    capture('GET', 'admin/media?page=1&pageSize=24&language=es').flush({ totalCount: 0 });
    expect((await media).totalCount).toBe(0);
  });
});
