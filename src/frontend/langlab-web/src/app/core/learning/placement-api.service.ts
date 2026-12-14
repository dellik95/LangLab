import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';

// --- Persistent Adaptive Placement DTOs (#37) ---
export interface AdaptivePlacementQuestionDto {
  readonly canSkip?: boolean;
  readonly kind?: 'choice' | 'cards' | 'gap' | 'phrase' | 'writing';
  readonly id: string;
  readonly levelBand: string;
  readonly skill: string;
  readonly prompt: string;
  readonly context: string | null;
  readonly options: readonly string[];
}

export interface AdaptivePlacementBandScoreDto {
  readonly levelCode: string;
  readonly correct: number;
  readonly total: number;
}

export interface PlacementAttemptDto {
  readonly usedAiEvaluation?: boolean;
  readonly attemptId: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly status: 'InProgress' | 'Completed' | 'Abandoned';
  readonly currentBand: string;
  readonly answeredCount: number;
  readonly totalPlannedQuestions: number;
  readonly nextQuestion: AdaptivePlacementQuestionDto | null;
  readonly readyToFinish: boolean;
  readonly recommendedLevel: string | null;
  readonly scorePercent: number;
  readonly correctCount: number;
  readonly summary: string | null;
  readonly strengths: readonly string[];
  readonly focusAreas: readonly string[];
  readonly breakdown: readonly AdaptivePlacementBandScoreDto[];
  readonly startedAtUtc: string;
  readonly completedAtUtc: string | null;
}

@Service()
export class PlacementApiService {
  private readonly http = inject(HttpClient);

  startOrResumePlacement(request: {
    targetLanguage?: string;
    instructionLocale?: string;
    forceRestart?: boolean;
    goals?: readonly string[];
  }): Observable<PlacementAttemptDto> {
    return this.http.post<PlacementAttemptDto>(API_ROUTES.mePlacement, request);
  }

  submitPlacementAnswer(
    attemptId: string,
    questionId: string,
    selectedOptionIndex: number | null,
    responseText?: string,
    skipped = false,
  ): Observable<PlacementAttemptDto> {
    return this.http.post<PlacementAttemptDto>(
      `${API_ROUTES.mePlacement}/${encodeURIComponent(attemptId)}/answers`,
      { questionId, selectedOptionIndex, responseText, skipped },
    );
  }

  finishPlacement(attemptId: string, selfNote?: string): Observable<PlacementAttemptDto> {
    return this.http.post<PlacementAttemptDto>(
      `${API_ROUTES.mePlacement}/${encodeURIComponent(attemptId)}/finish`,
      { selfNote: selfNote || null },
    );
  }

  getLatestPlacement(language?: string | null): Observable<PlacementAttemptDto | null> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.get<PlacementAttemptDto | null>(`${API_ROUTES.mePlacement}/latest`, { params });
  }
}
