import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { LearningPathPage } from './learning-path-page';

it('keeps expanded modules valid for the active course and allows collapsing the last module', async () => {
  const getLearningPath = vi.fn((_language: string, slug: string | null) => of({
    levels: [{ courseSlug: 'one' }, { courseSlug: 'two' }],
    activeCourseId: slug ?? 'one', modules: [{ moduleId: slug ?? 'one', status: 'Active' }],
  }));
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: VocabularyApiService, useValue: { getLearningPath } }] });
  TestBed.overrideComponent(LearningPathPage, { set: { template: '', imports: [] } });
  const fixture = TestBed.createComponent(LearningPathPage);
  const page = fixture.componentInstance;
  fixture.detectChanges();
  await fixture.whenStable();
  const old = page['path']()!.modules[0];
  expect(page['isModuleExpanded'](old)).toBe(true);
  page['toggleModule']('one');
  expect(page['isModuleExpanded'](old)).toBe(false);
  page['selectCourse']('unknown');
  page['selectCourse']('two');
  await fixture.whenStable();
  page['toggleModule']('one');
  expect(page['isModuleExpanded'](old)).toBe(false);
  expect(page['isModuleExpanded'](page['path']()!.modules[0])).toBe(true);
  expect(getLearningPath).toHaveBeenCalledTimes(2);
});
