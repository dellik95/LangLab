import { inject, Service } from '@angular/core';
import { EMPTY, expand, reduce } from 'rxjs';
import type { CourseSnapshot } from '../content/course.models';
import { PublishedCoursesApiService } from '../content/published-courses-api.service';

type TeamCourse = Pick<CourseSnapshot, 'id' | 'title' | 'levelCode'>;
const COURSE_PAGE_SIZE = 50;

@Service()
export class TeamCourses {
  private readonly courses = inject(PublishedCoursesApiService);

  forLanguage(targetLanguage: string) {
    const load = (page: number) => this.courses.queryCourses({
      search: null, targetLanguage, instructionLocale: null, levelCode: null, page, pageSize: COURSE_PAGE_SIZE,
    });
    return load(1).pipe(
      expand((result, index) => result.items.length && index + 1 < result.totalPages ? load(index + 2) : EMPTY),
      reduce((options, result) => {
        for (const { id, title, levelCode } of result.items) options.push({ id, title, levelCode });
        return options;
      }, [] as TeamCourse[]),
    );
  }
}
