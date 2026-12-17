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
