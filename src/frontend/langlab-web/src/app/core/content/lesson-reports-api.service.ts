import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';

export interface ContentIssueAttachmentDto {
  readonly mediaId: string;
  readonly url: string;
  readonly fileName: string;
  readonly mimeType: string;
  readonly sizeBytes: number;
}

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
  readonly attachments?: readonly ContentIssueAttachmentDto[];
}

@Service()
export class LessonReportsApiService {
  private readonly http = inject(HttpClient);

  uploadIssueScreenshot(lessonId: string, file: File): Observable<ContentIssueAttachmentDto> {
    const formData = new FormData();
    formData.append('file', file, file.name || 'image.png');
    return this.http.post<ContentIssueAttachmentDto>(
      `/api/lessons/${encodeURIComponent(lessonId)}/reports/screenshots`,
      formData,
    );
  }

  reportStudentLessonIssue(
    lessonId: string,
    category: string,
    description: string,
    attachmentMediaIds: readonly string[] = [],
  ): Observable<ContentIssueReportDto> {
    const body =
      attachmentMediaIds.length > 0
        ? { category, description, attachmentMediaIds }
        : { category, description };
    return this.http.post<ContentIssueReportDto>(
      `/api/lessons/${encodeURIComponent(lessonId)}/reports`,
      body,
    );
  }
}
