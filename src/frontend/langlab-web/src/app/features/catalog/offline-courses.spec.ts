import { PublishedCoursesApiService } from '../../core/content/published-courses-api.service';
import type { PublicCourseDetailDto, PublishedLessonDto } from '../../core/content/course.models';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { describe, expect, it, vi } from 'vitest';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { I18nStore } from '../../core/i18n/i18n.store';
import { OfflineStorageService, StoredOfflinePackage } from '../../core/offline/offline-storage.service';
import { ENTITLEMENT_KEYS, PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { CourseDetailPage } from './course-detail-page';

const SAMPLE_COURSE: PublicCourseDetailDto = {
  id: 'course-a1-id',
  slug: 'spanish-starter-a1',
  targetLanguage: 'es',
  instructionLocale: 'uk',
  levelScale: 'CEFR',
  levelCode: 'A1',
  title: 'Іспанська з нуля (A1)',
  summary: 'Стартовий курс іспанської',
  coverUrl: '/images/course-cover-spain.jpg',
  modules: [
    {
      id: 'mod-1',
      title: 'Перші кроки',
      summary: 'Вітання',
      position: 1,
      lessons: [
        {
          id: 'les-1',
          slug: 'greetings',
          title: 'Привітання',
          summary: 'Hola',
          position: 1,
        },
      ],
    },
  ],
};

describe('Offline Courses & Pro Entitlement Gating', () => {
  it('shows Offline · Pro lock link for Free users and hides download button', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ProfileApiService, useValue: { getProfile: () => of({ activeLanguageProfile: { goals: [] } }) } },
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({ slug: 'spanish-starter-a1' })), snapshot: { paramMap: convertToParamMap({ slug: 'spanish-starter-a1' }) } },
        },
        {
          provide: PublishedCoursesApiService,
          useValue: {
            getCourseBySlug: () => of(SAMPLE_COURSE),
            getCourseProgress: () =>
              of({
                courseId: SAMPLE_COURSE.id,
                courseSlug: SAMPLE_COURSE.slug,
                totalLessons: 1,
                completedLessons: 0,
                progressPercent: 0,
                completedLessonIds: [],
              }),
          },
        },
      ],
    });

    const session = TestBed.inject(SessionStore);
    session.setSession({
      accessToken: 'jwt-free',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      user: {
        id: 'u-free',
        email: 'free@langlab.local',
        displayName: 'Free Learner',
        roles: ['Student'],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.free,
        entitlements: { [ENTITLEMENT_KEYS.mobileOffline]: false },
      },
    });
    expect(session.hasOfflineAccess()).toBe(false);

    const fixture = TestBed.createComponent(CourseDetailPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const text = el.textContent ?? '';
    expect(text).toContain('Offline · Pro');
    expect(text).not.toContain('Зберегти офлайн');
    const pricingLink = el.querySelector('a[href*="/pricing"]');
    expect(pricingLink).toBeTruthy();
  });

  it('automatically caches course offline for Pro/Premium users without manual update/remove buttons', async () => {
    const mockPkg: StoredOfflinePackage = {
      storageKey: 'u-pro:course-a1-id',
      userId: 'u-pro',
      courseId: SAMPLE_COURSE.id,
      downloadedAtUtc: new Date().toISOString(),
      manifest: {
        courseId: SAMPLE_COURSE.id,
        courseSlug: SAMPLE_COURSE.slug,
        courseTitle: SAMPLE_COURSE.title,
        targetLanguage: 'es',
        levelCode: 'A1',
        program: 'Повна базова програма',
        manifestVersion: 1,
        checksumSha256: 'abc123',
        generatedAtUtc: new Date().toISOString(),
        summary: SAMPLE_COURSE.summary,
        coverUrl: SAMPLE_COURSE.coverUrl,
        instructionLocale: 'uk',
        levelScale: 'CEFR',
        lessons: [
          {
            lessonId: 'les-1',
            moduleId: 'mod-1',
            moduleTitle: 'Перші кроки',
            modulePosition: 1,
            lessonPosition: 1,
            slug: 'greetings',
            title: 'Привітання',
            summary: 'Hola',
            theoryText: 'Hola = Привіт',
            examplesText: '¡Hola, mundo!',
            contentJson: null,
            revisionNumber: 1,
          },
        ],
      },
    };

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ProfileApiService, useValue: { getProfile: () => of({ activeLanguageProfile: { goals: [] } }) } },
        {
          provide: ActivatedRoute,
          useValue: { paramMap: of(convertToParamMap({ slug: 'spanish-starter-a1' })), snapshot: { paramMap: convertToParamMap({ slug: 'spanish-starter-a1' }) } },
        },
        {
          provide: PublishedCoursesApiService,
          useValue: {
            getCourseBySlug: () => of({ ...SAMPLE_COURSE, program: 'Повна базова програма' }),
            getCourseProgress: () =>
              of({
                courseId: SAMPLE_COURSE.id,
                courseSlug: SAMPLE_COURSE.slug,
                totalLessons: 1,
                completedLessons: 0,
                progressPercent: 0,
                completedLessonIds: [],
              }),
          },
        },
      ],
    });

    const session = TestBed.inject(SessionStore);
    const offline = TestBed.inject(OfflineStorageService);
    const i18n = TestBed.inject(I18nStore);
    vi.spyOn(i18n, 'translate').mockImplementation((k) => k);
    const autoCacheSpy = vi.spyOn(offline, 'ensureCourseAutoCached').mockImplementation(async () => {
      offline.downloadedCourseIds.set(new Set([SAMPLE_COURSE.id]));
      return mockPkg;
    });

    session.setSession({
      accessToken: 'jwt-pro',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      user: {
        id: 'u-pro',
        email: 'pro@langlab.local',
        displayName: 'Pro Learner',
        roles: ['Student'],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.premium,
        entitlements: { [ENTITLEMENT_KEYS.mobileOffline]: true },
      },
    });
    expect(session.hasOfflineAccess()).toBe(true);

    const fixture = TestBed.createComponent(CourseDetailPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(autoCacheSpy).toHaveBeenCalledWith('u-pro', SAMPLE_COURSE.id, []);

    const updatedText = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(updatedText).toContain('m4.offlineBadge');
    expect(updatedText).toContain('Повна базова програма');
    expect(updatedText).not.toContain('m4.offlineSaveCourseBtn');
    expect(updatedText).not.toContain('m4.offlineUpdateCourseBtn');
    expect(updatedText).not.toContain('m4.offlineRemoveCourseBtn');
  });

  it('builds complete PublishedLessonDto & CourseDetailDto from stored offline package', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const offline = TestBed.inject(OfflineStorageService);
    const session = TestBed.inject(SessionStore);

    session.setOfflineSession({
      id: 'u-pro',
      email: 'pro@langlab.local',
      displayName: 'Pro Learner',
      roles: ['Student'],
      uiLocale: 'uk',
      activeTargetLanguage: 'es',
      onboardingCompleted: true,
      planCode: PLAN_CODES.premium,
      entitlements: { [ENTITLEMENT_KEYS.mobileOffline]: true },
    });
    expect(session.isAuthenticated()).toBe(true);
    expect(session.isOfflineSession()).toBe(true);
    expect(session.hasOfflineAccess()).toBe(true);

    const pkg: StoredOfflinePackage = {
      storageKey: 'u-pro:c1',
      userId: 'u-pro',
      courseId: 'c1',
      downloadedAtUtc: new Date().toISOString(),
      manifest: {
        courseId: 'c1',
        courseSlug: 'spanish-a1',
        courseTitle: 'Spanish A1',
        targetLanguage: 'es',
        levelCode: 'A1',
        manifestVersion: 2,
        checksumSha256: 'hash',
        generatedAtUtc: new Date().toISOString(),
        summary: 'Summary',
        coverUrl: '/images/course-cover-spain.jpg',
        instructionLocale: 'uk',
        levelScale: 'CEFR',
        lessons: [
          {
            lessonId: 'l1',
            moduleId: 'm1',
            moduleTitle: 'Module 1',
            modulePosition: 1,
            lessonPosition: 1,
            slug: 'l1',
            title: 'Lesson 1',
            summary: 'S1',
            theoryText: 'T1',
            examplesText: 'E1',
            contentJson: null,
            revisionNumber: 2,
          },
        ],
      },
      localProgress: {
        l1: {
          progressPercent: 100,
          isCompleted: true,
          stateJson: '{"done":true}',
          lastSectionId: 'handbook-s1',
          updatedAtUtc: new Date().toISOString(),
          completedAtUtc: new Date().toISOString(),
        },
      },
    };

    const detail = offline.buildCourseDetailFromPackage(pkg);
    const progress = offline.buildCourseProgressFromPackage(pkg);
    const cards = offline.buildCatalogCardsFromPackages([pkg]);

    expect(detail.modules.length).toBe(1);
    expect(detail.modules[0].lessons[0].id).toBe('l1');
    expect(progress.completedLessons).toBe(1);
    expect(progress.progressPercent).toBe(100);
    expect(cards[0].lessonCount).toBe(1);
  });
});
