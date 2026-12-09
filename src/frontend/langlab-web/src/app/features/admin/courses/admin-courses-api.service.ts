import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';

export type PublicationStatusValue = 'Draft' | 'Published' | 'Archived';

export interface AdminCourseSummaryDto {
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
  readonly status: PublicationStatusValue;
  readonly version: number;
  readonly moduleCount: number;
  readonly lessonCount: number;
  readonly createdAtUtc: string;
}

export interface AdminLessonDetailDto {
  readonly id: string;
  readonly moduleId: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly position: number;
  readonly status: PublicationStatusValue;
  readonly version: number;
  readonly contentJson?: string | null;
  readonly reviewStatus?: 'Draft' | 'InReview' | 'Approved' | 'Rejected';
  readonly reviewComment?: string | null;
  readonly isDemoPreview?: boolean;
}

export interface AdminModuleDetailDto {
  readonly id: string;
  readonly courseId: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
  readonly status: PublicationStatusValue;
  readonly version: number;
  readonly lessons: readonly AdminLessonDetailDto[];
}

export interface AdminCourseDetailDto {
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
  readonly status: PublicationStatusValue;
  readonly version: number;
  readonly modules: readonly AdminModuleDetailDto[];
}

export interface PagedCoursesDto {
  readonly items: readonly AdminCourseSummaryDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface AdminCoursesQueryDto {
  readonly search: string | null;
  readonly targetLanguage: string | null;
  readonly levelCode: string | null;
  readonly program?: string | null;
  readonly status: PublicationStatusValue | null;
  readonly page: number;
  readonly pageSize: number;
}

export interface CreateCourseDto {
  readonly slug: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly program?: string | null;
  readonly title: string;
  readonly summary: string;
  readonly coverUrl?: string | null;
}

export interface UpdateCourseDto {
  readonly title: string;
  readonly summary: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly program?: string | null;
  readonly instructionLocale: string;
  readonly coverUrl?: string | null;
  readonly expectedVersion: number;
}

export interface ChangeCourseStatusDto {
  readonly targetStatus: PublicationStatusValue;
  readonly expectedVersion: number;
}

export interface CreateModuleDto {
  readonly title: string;
  readonly summary: string;
}

export interface UpdateModuleDto {
  readonly title: string;
  readonly summary: string;
  readonly status: PublicationStatusValue;
  readonly expectedVersion: number;
}

export interface ReorderModulesDto {
  readonly orderedModuleIds: readonly string[];
}

export interface CreateLessonDto {
  readonly contentJson?: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly position?: number | null;
}

export interface UpdateLessonDto {
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly position: number;
  readonly status: PublicationStatusValue;
  readonly expectedVersion: number;
}

export interface AdminLessonPreviewDto {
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
  readonly status: PublicationStatusValue;
  readonly version: number;
  readonly contentJson?: string | null;
}

@Service()
export class AdminCoursesApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  queryCourses(query: AdminCoursesQueryDto): Observable<PagedCoursesDto> {
    return this.http.query<PagedCoursesDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminCourses),
      query,
    );
  }

  getCourse(id: string): Observable<AdminCourseDetailDto> {
    return this.http.get<AdminCourseDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminCourses}/${id}`),
    );
  }

  createCourse(payload: CreateCourseDto): Observable<AdminCourseDetailDto> {
    return this.http.post<AdminCourseDetailDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.adminCourses),
      payload,
    );
  }

  updateCourse(id: string, payload: UpdateCourseDto): Observable<AdminCourseDetailDto> {
    return this.http.put<AdminCourseDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminCourses}/${id}`),
      payload,
    );
  }

  changeStatus(id: string, payload: ChangeCourseStatusDto): Observable<AdminCourseDetailDto> {
    return this.http.patch<AdminCourseDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminCourses}/${id}/status`),
      payload,
    );
  }

  createModule(courseId: string, payload: CreateModuleDto): Observable<AdminModuleDetailDto> {
    return this.http.post<AdminModuleDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminCourses}/${courseId}/modules`),
      payload,
    );
  }

  updateModule(moduleId: string, payload: UpdateModuleDto): Observable<AdminModuleDetailDto> {
    return this.http.put<AdminModuleDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminModules}/${moduleId}`),
      payload,
    );
  }

  reorderModules(courseId: string, orderedModuleIds: readonly string[]): Observable<readonly AdminModuleDetailDto[]> {
    const body: ReorderModulesDto = { orderedModuleIds };
    return this.http.put<readonly AdminModuleDetailDto[]>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminCourses}/${courseId}/modules/reorder`),
      body,
    );
  }

  deleteModule(moduleId: string): Observable<void> {
    return this.http.delete<void>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminModules}/${moduleId}`),
    );
  }

  createLesson(moduleId: string, payload: CreateLessonDto): Observable<AdminLessonDetailDto> {
    return this.http.post<AdminLessonDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminModules}/${moduleId}/lessons`),
      payload,
    );
  }

  updateLesson(lessonId: string, payload: UpdateLessonDto): Observable<AdminLessonDetailDto> {
    return this.http.put<AdminLessonDetailDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminLessons}/${lessonId}`),
      payload,
    );
  }

  deleteLesson(lessonId: string): Observable<void> {
    return this.http.delete<void>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminLessons}/${lessonId}`),
    );
  }

  previewLesson(lessonId: string): Observable<AdminLessonPreviewDto> {
    return this.http.get<AdminLessonPreviewDto>(
      buildApiUrl(this.apiBaseUrl, `${API_ROUTES.adminLessons}/${lessonId}/preview`),
    );
  }
}
