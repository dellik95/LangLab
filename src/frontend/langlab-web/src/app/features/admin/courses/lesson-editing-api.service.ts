import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import type { PublicationStatusValue } from './admin-courses-api.service';

export type LessonReviewStatusValue = 'Draft' | 'InReview' | 'Approved' | 'Rejected';

export interface LessonCmsDetailDto {
  readonly id: string;
  readonly moduleId: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly position: number;
  readonly status: PublicationStatusValue;
  readonly reviewStatus: LessonReviewStatusValue;
  readonly reviewComment: string | null;
  readonly submittedForReviewAtUtc: string | null;
  readonly reviewedBy: string | null;
  readonly reviewedAtUtc: string | null;
  readonly publishedRevisionId: string | null;
  readonly isDemoPreview: boolean;
  readonly version: number;
}

export interface SaveLessonBlocksRequest {
  readonly status?: PublicationStatusValue;
  readonly expectedVersion?: number;
  readonly title: string | null;
  readonly summary: string | null;
  readonly theoryText: string | null;
  readonly examplesText: string | null;
  readonly contentJson: string | null;
  readonly changeSummary: string | null;
  readonly isDemoPreview?: boolean | null;
}

@Service()
export class LessonEditingApiService {
  private readonly http = inject(HttpClient);

  reorderLessons(moduleId: string, orderedLessonIds: readonly string[]): Observable<readonly LessonCmsDetailDto[]> {
    return this.http.put<readonly LessonCmsDetailDto[]>(
      `/api/admin/modules/${encodeURIComponent(moduleId)}/lessons/reorder`,
      { orderedLessonIds },
    );
  }

  moveLesson(lessonId: string, targetModuleId: string, position?: number): Observable<LessonCmsDetailDto> {
    return this.http.post<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/move`,
      { targetModuleId, position: position ?? null },
    );
  }

  getLessonDetail(lessonId: string): Observable<LessonCmsDetailDto> {
    return this.http.get<LessonCmsDetailDto>(`/api/admin/lessons/${encodeURIComponent(lessonId)}`);
  }

  saveLessonBlocks(lessonId: string, request: SaveLessonBlocksRequest): Observable<LessonCmsDetailDto> {
    return this.http.put<LessonCmsDetailDto>(
      `/api/admin/lessons/${encodeURIComponent(lessonId)}/blocks`,
      request,
    );
  }
}
