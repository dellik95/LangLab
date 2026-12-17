import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';

export interface ContentIssueReportDto {
  readonly id: string;
  readonly lessonId: string;
  readonly lessonTitle: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly reportedBy: string;
  readonly category: string;
  readonly description: string;
  readonly status: 'Open' | 'InProgress' | 'Resolved' | 'Dismissed' | string;
  readonly resolvedBy: string | null;
  readonly resolutionNote: string | null;
  readonly resolvedAtUtc: string | null;
  readonly createdAtUtc: string;
}

@Service()
export class LessonReportsApiService {
  private readonly http = inject(HttpClient);

  reportStudentLessonIssue(lessonId: string, category: string, description: string): Observable<ContentIssueReportDto> {
    return this.http.post<ContentIssueReportDto>(
      `/api/lessons/${encodeURIComponent(lessonId)}/reports`,
      { category, description },
    );
  }
}
