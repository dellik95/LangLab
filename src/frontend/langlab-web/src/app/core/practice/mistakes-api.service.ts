import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import { MistakesQueueDto } from './mistakes.models';
import { ExerciseSessionDto } from './practice.models';

@Injectable({ providedIn: 'root' })
export class MistakesApiService {
  private readonly http = inject(HttpClient);

  getMistakes(language?: string, limit = 30): Observable<MistakesQueueDto> {
    let params = new HttpParams().set('limit', String(limit));
    if (language) {
      params = params.set('language', language);
    }
    return this.http.get<MistakesQueueDto>(API_ROUTES.meMistakes, { params });
  }

  startMicroSession(targetLanguage?: string, maxItems = 8): Observable<ExerciseSessionDto> {
    return this.http.post<ExerciseSessionDto>(API_ROUTES.meMistakesSession, {
      targetLanguage: targetLanguage ?? null,
      maxItems,
    });
  }
}
