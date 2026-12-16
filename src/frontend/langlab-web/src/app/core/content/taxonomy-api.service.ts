import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export interface ContentCategoryDto {
  readonly id: string;
  readonly slug: string;
  readonly name: string;
  readonly description: string;
  readonly displayOrder: number;
  readonly courseCount: number;
}

export interface ContentTagDto {
  readonly id: string;
  readonly slug: string;
  readonly name: string;
  readonly usageCount: number;
}

export interface CourseTaxonomySummaryDto {
  readonly courseId: string;
  readonly title: string;
  readonly summary: string;
  readonly targetLanguage: string;
  readonly status: string;
  readonly categoryId: string | null;
  readonly categorySlug: string | null;
  readonly categoryName: string | null;
  readonly tags: readonly ContentTagDto[];
}

@Service()
export class TaxonomyApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  listCategories(): Observable<readonly ContentCategoryDto[]> {
    return this.http.get<readonly ContentCategoryDto[]>(this.url(API_ROUTES.adminCategories));
  }

  createCategory(payload: { name: string; slug?: string | null; description?: string | null; displayOrder?: number }): Observable<ContentCategoryDto> {
    return this.http.post<ContentCategoryDto>(this.url(API_ROUTES.adminCategories), payload);
  }

  deleteCategory(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`${API_ROUTES.adminCategories}/${encodeURIComponent(id)}`));
  }

  listTags(): Observable<readonly ContentTagDto[]> {
    return this.http.get<readonly ContentTagDto[]>(this.url(API_ROUTES.adminTags));
  }

  createTag(payload: { name: string; slug?: string | null }): Observable<ContentTagDto> {
    return this.http.post<ContentTagDto>(this.url(API_ROUTES.adminTags), payload);
  }

  deleteTag(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`${API_ROUTES.adminTags}/${encodeURIComponent(id)}`));
  }

  assignTag(entityType: string, entityId: string, tagId: string): Observable<readonly ContentTagDto[]> {
    return this.http.post<readonly ContentTagDto[]>(this.url(API_ROUTES.adminTagAssignments), { entityType, entityId, tagId });
  }

  removeTagAssignment(entityType: string, entityId: string, tagId: string): Observable<readonly ContentTagDto[]> {
    const params = new HttpParams().set('entityType', entityType).set('entityId', entityId).set('tagId', tagId);
    return this.http.delete<readonly ContentTagDto[]>(this.url(API_ROUTES.adminTagAssignments), { params });
  }

  assignCourseCategory(courseId: string, categoryId: string | null): Observable<void> {
    return this.http.patch<void>(this.url(API_ROUTES.adminCourseCategory), { courseId, categoryId });
  }

  listTaxonomyCourses(category?: string, tag?: string, locale?: string): Observable<readonly CourseTaxonomySummaryDto[]> {
    let params = new HttpParams();
    if (category) params = params.set('category', category);
    if (tag) params = params.set('tag', tag);
    if (locale) params = params.set('locale', locale);
    return this.http.get<readonly CourseTaxonomySummaryDto[]>(this.url(API_ROUTES.adminTaxonomyCourses), { params });
  }
}
