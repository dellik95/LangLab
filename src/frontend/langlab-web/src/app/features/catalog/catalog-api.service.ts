import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../core/api/api-config';
import { API_ROUTES } from '../../core/constants/app.constants';

export interface CatalogCoursesQueryDto {
  readonly search: string | null;
  readonly targetLanguage: string | null;
  readonly instructionLocale: string | null;
  readonly levelCode: string | null;
  readonly program?: string | null;
  readonly page: number;
  readonly pageSize: number;
}

export interface PublicCourseCardDto {
  readonly id: string;
  readonly slug: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly program?: string | null;
  readonly title: string;
  readonly summary: string;
  readonly coverUrl: string | null;
  readonly moduleCount: number;
  readonly lessonCount: number;
}

export interface PagedPublicCatalogDto {
  readonly items: readonly PublicCourseCardDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface PublicSyllabusLessonDto {
  readonly id: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
}

export interface PublicSyllabusModuleDto {
  readonly id: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
  readonly lessons: readonly PublicSyllabusLessonDto[];
}

export interface PublicCourseDetailDto {
  readonly id: string;
  readonly slug: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly program?: string | null;
  readonly title: string;
  readonly summary: string;
  readonly coverUrl: string | null;
  readonly modules: readonly PublicSyllabusModuleDto[];
}

export interface LessonProgressDto {
  readonly trainerGeneration?: string;
  readonly lessonId: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly updatedAtUtc: string;
  readonly completedAtUtc: string | null;
  readonly lastSectionId?: string | null;
  readonly activeDurationSec?: number;
}

export interface SaveLessonProgressPayload {
  readonly expectedGeneration?: string;
  readonly eventId?: string;
  readonly occurredAtUtc?: string;
  readonly activeDurationSec?: number;
  readonly resetTrainer?: boolean;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly lastSectionId?: string | null;
}

export interface CourseProgressSummaryDto {
  readonly courseId: string;
  readonly courseSlug: string;
  readonly totalLessons: number;
  readonly completedLessons: number;
  readonly progressPercent: number;
  readonly completedLessonIds: readonly string[];
}

export interface PublishedLessonDto {
  readonly id: string;
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly moduleId: string;
  readonly moduleTitle: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly previousLessonId: string | null;
  readonly nextLessonId: string | null;
  readonly syllabus: readonly PublicSyllabusModuleDto[];
  readonly progress: LessonProgressDto | null;
  readonly completedLessonIds: readonly string[];
}

@Service()
export class CatalogApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  queryCourses(query: CatalogCoursesQueryDto): Observable<PagedPublicCatalogDto> {
    return this.http.query<PagedPublicCatalogDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.courses),
      query,
    );
  }

  getCourseBySlug(slug: string): Observable<PublicCourseDetailDto> {
    return this.http.get<PublicCourseDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.courses}/${encodeURIComponent(slug)}`),
    );
  }

  getCourseProgress(slug: string): Observable<CourseProgressSummaryDto> {
    return this.http.get<CourseProgressSummaryDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.courses}/${encodeURIComponent(slug)}/progress`),
    );
  }

  getLesson(id: string): Observable<PublishedLessonDto> {
    return this.http.get<PublishedLessonDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.lessons}/${encodeURIComponent(id)}`),
    );
  }

  saveLessonProgress(id: string, payload: SaveLessonProgressPayload): Observable<LessonProgressDto> {
    return this.http.put<LessonProgressDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.lessons}/${encodeURIComponent(id)}/progress`),
      payload,
      { keepalive: new Blob([JSON.stringify(payload)]).size < 64 * 1024 },
    );
  }
}
