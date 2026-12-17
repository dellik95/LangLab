import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import type { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import type {
  CreateSpeechAttemptRequest,
  SpeakingPromptDto,
  SpeechAttemptDto,
  SpeechAttemptSummaryDto,
} from './ai.models';

@Service()
export class SpeakingApi {
  private readonly http = inject(HttpClient);


  listSpeakingPrompts(language: string, locale: string): Observable<readonly SpeakingPromptDto[]> {
    const params = new HttpParams().set('language', language).set('locale', locale);
    return this.http.get<readonly SpeakingPromptDto[]>(`${API_ROUTES.aiSpeechAttempts}/prompts`, { params });
  }

  listSpeechAttempts(limit = 20): Observable<readonly SpeechAttemptSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly SpeechAttemptSummaryDto[]>(API_ROUTES.aiSpeechAttempts, { params });
  }

  createSpeechAttempt(request: CreateSpeechAttemptRequest): Observable<SpeechAttemptDto> {
    return this.http.post<SpeechAttemptDto>(API_ROUTES.aiSpeechAttempts, request);
  }

  getSpeechAttempt(attemptId: string): Observable<SpeechAttemptDto> {
    return this.http.get<SpeechAttemptDto>(`${API_ROUTES.aiSpeechAttempts}/${encodeURIComponent(attemptId)}`);
  }

  deleteSpeechAttemptAudio(attemptId: string): Observable<SpeechAttemptDto> {
    return this.http.delete<SpeechAttemptDto>(`${API_ROUTES.aiSpeechAttempts}/${encodeURIComponent(attemptId)}/audio`);
  }
}
