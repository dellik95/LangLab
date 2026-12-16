import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import type { SaveLessonProgressPayload } from '../progress/progress.models';
import type { PublishedLessonDto, LessonProgressDto } from './course.models';

@Service()
export class PublishedLessonsApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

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
