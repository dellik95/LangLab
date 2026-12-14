import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import { ExerciseSessionDto } from '../practice/practice.models';

// --- Grammar DTOs (#36) ---
export interface GrammarExampleDto {
  readonly id: string;
  readonly targetText: string;
  readonly translationUk: string;
  readonly translationEn: string;
  readonly noteUk: string | null;
  readonly noteEn: string | null;
}

export interface GrammarRuleItemDto {
  readonly labelUk: string;
  readonly labelEn: string;
  readonly valueUk: string;
  readonly valueEn: string;
  readonly example: string | null;
}

export interface GrammarCommonMistakeDto {
  readonly wrong: string;
  readonly right: string;
  readonly noteUk: string;
  readonly noteEn: string;
}

export interface GrammarTopicSummaryDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly slug: string;
  readonly titleUk: string;
  readonly titleEn: string;
  readonly category: string;
  readonly levelCode: string;
  readonly summaryUk: string;
  readonly summaryEn: string;
  readonly formula: string | null;
  readonly exampleCount: number;
  readonly exerciseCount: number;
  readonly status: string;
}

export interface GrammarTopicDetailDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly slug: string;
  readonly titleUk: string;
  readonly titleEn: string;
  readonly category: string;
  readonly levelCode: string;
  readonly summaryUk: string;
  readonly summaryEn: string;
  readonly explanationUk: string;
  readonly explanationEn: string;
  readonly formula: string | null;
  readonly rules: readonly GrammarRuleItemDto[];
  readonly commonMistakes: readonly GrammarCommonMistakeDto[];
  readonly examples: readonly GrammarExampleDto[];
  readonly linkedExerciseCount: number;
  readonly status: string;
}

@Service()
export class GrammarApiService {
  private readonly http = inject(HttpClient);

  listGrammarTopics(filters?: {
    language?: string | null;
    level?: string | null;
    category?: string | null;
    search?: string | null;
  }): Observable<readonly GrammarTopicSummaryDto[]> {
    let params = new HttpParams();
    if (filters?.language) params = params.set('language', filters.language);
    if (filters?.level) params = params.set('level', filters.level);
    if (filters?.category) params = params.set('category', filters.category);
    if (filters?.search) params = params.set('search', filters.search);
    return this.http.get<readonly GrammarTopicSummaryDto[]>(API_ROUTES.grammar, { params });
  }

  getGrammarTopic(slug: string, language?: string | null): Observable<GrammarTopicDetailDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.get<GrammarTopicDetailDto>(
      `${API_ROUTES.grammar}/${encodeURIComponent(slug)}`,
      { params },
    );
  }

  startGrammarPractice(slug: string, language?: string | null): Observable<ExerciseSessionDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.post<ExerciseSessionDto>(
      `${API_ROUTES.grammar}/${encodeURIComponent(slug)}/practice`,
      {},
      { params },
    );
  }
}
