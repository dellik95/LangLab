import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import type { CourseProgressSummaryDto, PublicCourseCardDto, PublicCourseDetailDto } from './course.models';

export interface CatalogCoursesQueryDto {
  readonly search: string | null;
  readonly targetLanguage: string | null;
  readonly instructionLocale: string | null;
  readonly levelCode: string | null;
  readonly program?: string | null;
  readonly page: number;
  readonly pageSize: number;
}

export interface PagedPublicCatalogDto {
  readonly items: readonly PublicCourseCardDto[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

@Service()
export class PublishedCoursesApiService {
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
}
