import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { SESSION_API_ROUTES } from '../constants/app.constants';

export type UiThemeValue = 'System' | 'Light' | 'Dark';
export type OnboardingStepValue = 'NotStarted' | 'Goals' | 'Level' | 'Interests' | 'Plan' | 'Completed';

export interface UserLanguageProfileDto {
  readonly targetLanguage: string;
  readonly levelScale: string;
  readonly levelCode: string | null;
  readonly dailyGoalPoints: number;
  readonly onboardingStep: OnboardingStepValue;
  readonly completedAtUtc: string | null;
  readonly goals: readonly string[];
  readonly interests: readonly string[];
  readonly version: number;
}

export interface UserProfileDto {
  readonly userId: string;
  readonly email: string;
  readonly displayName: string;
  readonly uiLocale: string;
  readonly nativeLanguage: string;
  readonly timezone: string;
  readonly theme: UiThemeValue;
  readonly activeTargetLanguage: string;
  readonly version: number;
  readonly activeLanguageProfile: UserLanguageProfileDto;
}

export interface PatchUserProfileDto {
  readonly expectedVersion: number;
  readonly displayName?: string;
  readonly uiLocale?: string;
  readonly nativeLanguage?: string;
  readonly timezone?: string;
  readonly theme?: UiThemeValue;
  readonly activeTargetLanguage?: string;
  readonly levelCode?: string;
  readonly dailyGoalPoints?: number;
  readonly onboardingStep?: OnboardingStepValue;
  readonly goals?: readonly string[];
  readonly interests?: readonly string[];
  readonly completeOnboarding?: boolean;
}

@Service()
export class ProfileApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  getProfile(targetLanguage?: string): Observable<UserProfileDto> {
    const params = targetLanguage ? new HttpParams().set('targetLanguage', targetLanguage) : undefined;
    return this.http.get<UserProfileDto>(buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.meProfile), { params });
  }

  patchProfile(payload: PatchUserProfileDto): Observable<UserProfileDto> {
    return this.http.patch<UserProfileDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.meProfile),
      payload,
    );
  }

  updateUiLocale(uiLocale: string): Observable<{ readonly uiLocale: string; readonly profileVersion: number }> {
    return this.http.put<{ readonly uiLocale: string; readonly profileVersion: number }>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.meLocale),
      { uiLocale },
    );
  }
}
