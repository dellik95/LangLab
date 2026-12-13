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

// --- Gamification DTOs (#33) ---
export interface UserAchievementDto {
  readonly id: string;
  readonly code: string;
  readonly category: string;
  readonly icon: string;
  readonly titleUk: string;
  readonly titleEn: string;
  readonly descriptionUk: string;
  readonly descriptionEn: string;
  readonly progressValue: number;
  readonly targetValue: number;
  readonly progressPercent: number;
  readonly xpReward: number;
  readonly isUnlocked: boolean;
  readonly unlockedAtUtc: string | null;
}

export interface AchievementsOverviewDto {
  readonly targetLanguage: string;
  readonly totalXp: number;
  readonly currentStreak: number;
  readonly longestStreak: number;
  readonly levelNumber: number;
  readonly levelXpProgress: number;
  readonly levelXpTarget: number;
  readonly unlockedCount: number;
  readonly totalCount: number;
  readonly achievements: readonly UserAchievementDto[];
}

export interface DailyChallengeDto {
  readonly id: string;
  readonly code: string;
  readonly titleUk: string;
  readonly titleEn: string;
  readonly descriptionUk: string;
  readonly descriptionEn: string;
  readonly progressValue: number;
  readonly targetValue: number;
  readonly progressPercent: number;
  readonly xpReward: number;
  readonly isCompleted: boolean;
  readonly completedAtUtc: string | null;
}

export interface TodayChallengesDto {
  readonly targetLanguage: string;
  readonly localDate: string;
  readonly completedCount: number;
  readonly totalCount: number;
  readonly challenges: readonly DailyChallengeDto[];
}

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
export class Wave5LearningApiService {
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

  getAchievements(language?: string | null): Observable<AchievementsOverviewDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.get<AchievementsOverviewDto>(API_ROUTES.meAchievements, { params });
  }

  getTodayChallenges(language?: string | null): Observable<TodayChallengesDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.get<TodayChallengesDto>(API_ROUTES.meChallengesToday, { params });
  }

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
