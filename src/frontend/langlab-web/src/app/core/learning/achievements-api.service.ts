import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';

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

@Service()
export class AchievementsApiService {
  private readonly http = inject(HttpClient);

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
}
