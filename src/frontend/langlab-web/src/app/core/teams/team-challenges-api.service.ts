import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export interface GroupChallengeDto {
  readonly id: string;
  readonly teamId: string;
  readonly title: string;
  readonly metric: string;
  readonly fromUtc: string;
  readonly toUtc: string;
  readonly targetValue: number;
  readonly currentValue: number;
  readonly progressPercent: number;
  readonly isActive: boolean;
}

const DEFAULT_CHALLENGE_DURATION_DAYS = 7;

@Service()
export class TeamChallengesApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  listTeamChallenges(teamId: string): Observable<readonly GroupChallengeDto[]> {
    return this.http.get<readonly GroupChallengeDto[]>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/challenges`));
  }

  createTeamChallenge(teamId: string, title: string, metric: 'xp' | 'lessons', targetValue: number, durationDays = DEFAULT_CHALLENGE_DURATION_DAYS): Observable<GroupChallengeDto> {
    return this.http.post<GroupChallengeDto>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/challenges`), {
      title,
      metric,
      targetValue,
      durationDays,
    });
  }
}
