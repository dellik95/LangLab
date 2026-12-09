import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { CourseCardData, UiCourseCard } from './ui-course-card';

const SAMPLE_CARD: CourseCardData = {
  id: 'course-1',
  slug: 'spanish-starter-a1',
  title: 'Іспанська з нуля (A1)',
  summary: 'Повний базовий курс іспанської мови',
  levelCode: 'A1',
  program: 'Повна базова програма',
  targetLanguage: 'es',
  instructionLocale: 'uk',
  coverUrl: '/images/course-cover-spain.jpg',
  moduleCount: 5,
  lessonCount: 20,
};

describe('UiCourseCard navigation & program display', () => {
  it('navigates to courses/{slug} when clicking the card body and renders program without CEFR', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([])],
    });

    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    const fixture = TestBed.createComponent(UiCourseCard);
    fixture.componentRef.setInput('course', SAMPLE_CARD);
    fixture.componentRef.setInput('linkTo', ['/app/courses', SAMPLE_CARD.slug]);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const text = el.textContent ?? '';
    expect(text).toContain('Повна базова програма');
    expect(text).not.toContain('CEFR');

    // Click on the summary paragraph (card body) -> navigates to courses/{slug}
    const summary = el.querySelector('p') as HTMLElement;
    summary.click();
    expect(navSpy).toHaveBeenCalledWith(['/app/courses', 'spanish-starter-a1']);
  });

  it('uses courses/{slug} on CTA when not started, and direct lesson link when started without triggering card click', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([])],
    });

    const router = TestBed.inject(Router);
    const navSpy = vi.spyOn(router, 'navigate').mockResolvedValue(true);
    const navByUrlSpy = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    const fixture = TestBed.createComponent(UiCourseCard);
    fixture.componentRef.setInput('course', SAMPLE_CARD);
    fixture.componentRef.setInput('linkTo', ['/app/courses', SAMPLE_CARD.slug]);
    fixture.componentRef.setInput('ctaLinkTo', null);
    fixture.detectChanges();

    const el = fixture.nativeElement as HTMLElement;
    const ctaNotStarted = el.querySelector('ll-link a') as HTMLAnchorElement;
    expect(ctaNotStarted.getAttribute('href')).toBe('/app/courses/spanish-starter-a1');

    // Switch to started course: CTA points to active lesson and clicking it does not trigger card body click
    fixture.componentRef.setInput('ctaLinkTo', ['/app/lessons', 'lesson-42']);
    fixture.componentRef.setInput('ctaLabel', 'Продовжити');
    fixture.componentRef.setInput('progressPercent', 35);
    fixture.detectChanges();

    const ctaStarted = el.querySelector('ll-link a') as HTMLAnchorElement;
    expect(ctaStarted.getAttribute('href')).toBe('/app/lessons/lesson-42');
    expect(ctaStarted.textContent).toContain('Продовжити');
    expect(el.textContent).toContain('35%');

    ctaStarted.click();
    expect(navByUrlSpy).toHaveBeenCalledTimes(1);
    expect(navSpy).not.toHaveBeenCalledWith(['/app/courses', 'spanish-starter-a1']);
  });
});
