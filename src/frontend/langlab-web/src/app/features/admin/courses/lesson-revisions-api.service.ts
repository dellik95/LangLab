import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import type { LessonCmsDetailDto } from './lesson-editing-api.service';

export interface LessonRevisionDto {
  readonly id: string;
  readonly lessonId: string;
  readonly targetLanguage: string;
  readonly revisionNumber: number;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly changeSummary: string | null;
  readonly isPublishedSnapshot: boolean;
  readonly createdBy: string | null;
  readonly createdAtUtc: string;
}

@Service()
export class LessonRevisionsApiService {
  private readonly http = inject(HttpClient);

  getLessonRevisions(lessonId: string): Observable<readonly LessonRevisionDto[]> {
    return this.http.get<readonly LessonRevisionDto[]>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/revisions`,
    );
  }

  restoreLessonRevision(lessonId: string, revisionId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/revisions/${encodeURIComponent(revisionId)}/restore`,
      {},
    );
  }

  submitLessonForReview(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/submit-review`,
      {},
    );
  }

  approveLessonReview(lessonId: string, comment: string | null = null): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/approve`,
      { comment },
    );
  }

  rejectLessonReview(lessonId: string, comment: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/reject`,
      { comment },
    );
  }

  publishLessonCms(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/publish`,
      {},
    );
  }
}
