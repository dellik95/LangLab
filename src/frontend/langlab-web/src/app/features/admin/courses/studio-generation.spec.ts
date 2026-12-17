import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { EMPTY, of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { AdminAiCourseStudioPage } from './admin-ai-course-studio-page';
import {
  CourseStudioApiService,
  type GenerateCourseBlueprintRequestDto,
} from './course-studio-api.service';
import { StudioGeneration } from './studio-generation';

const source = { sourceText: 'lesson source' } as GenerateCourseBlueprintRequestDto;
const outline = {
  modules: [
    { lessons: [{ title: 'Edited', contentJson: 'original' }, { title: 'One' }, { title: 'Two' }] },
  ],
};
const result = { contentJson: '{"sections":[]}' };

function setup() {
  const generateLessonBlocks = vi.fn().mockReturnValue(of(result));
  const pending = new Subject<{ courseId: string }>();
  const commitCourseBlueprint = vi.fn(() => pending);
  const api = {
    generateCourseBlueprint: () => of(outline),
    generateLessonBlocks,
    commitCourseBlueprint,
  };
  const navigate = vi.fn();
  TestBed.configureTestingModule({
    providers: [
      StudioGeneration,
      { provide: CourseStudioApiService, useValue: api },
      { provide: Router, useValue: { navigate } },
    ],
  });
  return {
    generation: TestBed.inject(StudioGeneration),
    generateLessonBlocks,
    commitCourseBlueprint,
    navigate,
    pending,
  };
}

it('retries only the failed lesson and keeps the adjacent edited and generated lessons intact', async () => {
  const { generation, generateLessonBlocks } = setup();
  generateLessonBlocks.mockReturnValueOnce(throwError(() => new Error('one')));
  await expect(generation.run(source)).rejects.toThrow('one');
  const previous = generation.blueprint()!.modules[0].lessons;
  expect(generation.failed(0, 1)).toBe(true);
  expect(previous[2].contentJson).toBe(result.contentJson);
  await generation.run(undefined, { module: 0, lesson: 1 });
  expect(generateLessonBlocks.mock.calls.map(([r]) => r.topicOrTitle)).toEqual([
    'One',
    'Two',
    'One',
  ]);
  const lessons = generation.blueprint()!.modules[0].lessons;
  expect(lessons[0]).toBe(previous[0]);
  expect(lessons[2]).toBe(previous[2]);
  expect(generation.failed(0, 1)).toBe(false);
});

it('cancels the active request and distinguishes an empty response from cancellation', async () => {
  const { generation, generateLessonBlocks } = setup();
  const late = new Subject<typeof result>();
  generateLessonBlocks.mockReturnValueOnce(late);
  const pending = generation.run(source);
  await Promise.resolve();
  expect(late.observed).toBe(true);
  generation.cancel();
  await pending;
  expect(late.observed).toBe(false);
  expect(generation.cancelled()).toBe(true);
  expect(generation.failed(0, 1)).toBe(false);
  generateLessonBlocks.mockReturnValueOnce(EMPTY);
  await expect(generation.run()).rejects.toThrow('Empty lesson');
  expect(generation.failed(0, 1)).toBe(true);
});

it('commits a completed outline once, even during navigation', async () => {
  const { generation, commitCourseBlueprint, navigate, pending } = setup();
  const page = TestBed.runInInjectionContext(() => new AdminAiCourseStudioPage()) as unknown as {
    commitBlueprint(): Promise<void>;
  };
  await generation.run(source);
  const first = page.commitBlueprint();
  await page.commitBlueprint();
  pending.next({ courseId: 'course' });
  await first;
  await page.commitBlueprint();
  expect(commitCourseBlueprint).toHaveBeenCalledOnce();
  expect(navigate).toHaveBeenCalledWith(['/admin/courses', 'course']);
});
