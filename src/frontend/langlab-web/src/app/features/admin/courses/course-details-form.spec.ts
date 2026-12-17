import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { AdminCoursesApiService } from './admin-courses-api.service';
import { CourseDetailsForm } from './course-details-form';

it('holds edits and the original optimistic version on same-course refresh only', async () => {
  const updateCourse = vi.fn(() => of({}));
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      { provide: AdminCoursesApiService, useValue: { updateCourse } },
    ],
  });
  const fixture = TestBed.createComponent(CourseDetailsForm);
  const form = fixture.componentInstance as unknown as {
    formModel(): { title: string };
    updateField(key: string, value: string): void;
    onSubmit(event: Event): Promise<void>;
  };
  const course = {
    id: 'a',
    title: 'Initial',
    targetLanguage: 'es',
    levelScale: 'CEFR',
    levelCode: 'A1',
    instructionLocale: 'en',
    version: 3,
  };
  fixture.componentRef.setInput('editingCourse', course);
  expect(form.formModel().title).toBe('Initial');
  form.updateField('title', 'Mine');
  fixture.componentRef.setInput('editingCourse', { ...course, title: 'Server', version: 4 });
  expect(form.formModel().title).toBe('Mine');
  await form.onSubmit(new Event('submit'));
  expect(updateCourse).toHaveBeenCalledWith(
    'a',
    expect.objectContaining({ title: 'Mine', expectedVersion: 3 }),
  );
  fixture.componentRef.setInput('editingCourse', { ...course, id: 'b' });
  expect(form.formModel().title).toBe('Initial');
});

it('links missing fields to their errors and clears them as the author fixes the form', () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const fixture = TestBed.createComponent(CourseDetailsForm);
  const host: HTMLElement = fixture.nativeElement;
  fixture.detectChanges();
  host.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
  fixture.detectChanges();
  const title = host.querySelector<HTMLInputElement>('#course-title')!;
  expect(title.getAttribute('aria-invalid')).toBe('true');
  expect(title.getAttribute('aria-describedby')).toBe('course-title-error');
  expect(host.querySelector('#course-title-error')?.textContent?.trim()).toBeTruthy();
  expect(host.querySelector('[role="alert"]')).toBeTruthy();
  title.value = 'Greetings';
  title.dispatchEvent(new Event('input'));
  fixture.detectChanges();
  expect(title.hasAttribute('aria-invalid')).toBe(false);
  expect(title.hasAttribute('aria-describedby')).toBe(false);
  expect(host.querySelector('#course-slug')?.getAttribute('aria-invalid')).toBe('true');
});
