import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import { DEFAULT_LOCALES } from '../constants/app.constants';

export interface LeaderboardPreferenceDto {
  readonly targetLanguage: string;
  readonly isOptedIn: boolean;
  readonly publicAlias: string;
  readonly updatedAtUtc: string | null;
}

export interface LeaderboardRowDto {
  readonly rank: number;
  readonly userId: string;
  readonly publicAlias: string;
  readonly periodXp: number;
  readonly league: string;
  readonly isCurrentUser: boolean;
  readonly firstEarnedAtUtc: string;
}

export interface LeaderboardResponseDto {
  readonly period: string;
  readonly scope: string;
  readonly targetLanguage: string;
  readonly periodStartUtc: string;
  readonly periodEndUtc: string;
  readonly isCurrentUserOptedIn: boolean;
  readonly currentUserLeague: string;
  readonly currentUserRank: number | null;
  readonly entries: readonly LeaderboardRowDto[];
}

@Service()
export class LeaderboardApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  getLeaderboardPreference(targetLanguage: string = DEFAULT_LOCALES.defaultTarget): Observable<LeaderboardPreferenceDto> {
    const params = new HttpParams().set('targetLanguage', targetLanguage);
    return this.http.get<LeaderboardPreferenceDto>(this.url(API_ROUTES.meLeaderboardPreference), { params });
  }

  updateLeaderboardPreference(targetLanguage: string, isOptedIn: boolean, publicAlias: string): Observable<LeaderboardPreferenceDto> {
    return this.http.put<LeaderboardPreferenceDto>(this.url(API_ROUTES.meLeaderboardPreference), {
      targetLanguage,
      isOptedIn,
      publicAlias,
    });
  }

  getLeaderboard(period: 'weekly' | 'monthly', scope: 'global' | 'team', targetLanguage: string = DEFAULT_LOCALES.defaultTarget, teamId?: string | null): Observable<LeaderboardResponseDto> {
    let params = new HttpParams().set('period', period).set('scope', scope).set('targetLanguage', targetLanguage);
    if (teamId) params = params.set('teamId', teamId);
    return this.http.get<LeaderboardResponseDto>(this.url(API_ROUTES.leaderboards), { params });
  }
}
