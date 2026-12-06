import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';

export interface TeamSummaryDto {
  readonly id: string;
  readonly name: string;
  readonly targetLanguage: string;
  readonly seatLimit: number;
  readonly activeMemberCount: number;
  readonly myRole: string;
  readonly createdAtUtc: string;
}

export interface TeamMemberDto {
  readonly userId: string;
  readonly displayName: string;
  readonly email: string;
  readonly role: string;
  readonly joinedAtUtc: string;
  readonly periodXp: number;
  readonly completedLessons: number;
}

export interface TeamInviteCreatedDto {
  readonly invitationId: string;
  readonly teamId: string;
  readonly email: string;
  readonly rawToken: string;
  readonly expiresAtUtc: string;
}

export interface TeamAssignmentDto {
  readonly id: string;
  readonly courseId: string;
  readonly courseTitle: string;
  readonly levelCode: string;
  readonly dueAtUtc: string | null;
  readonly assignedMembersCompleted: number;
  readonly totalActiveMembers: number;
}

export interface TeamProgressDto {
  readonly team: TeamSummaryDto;
  readonly members: readonly TeamMemberDto[];
  readonly assignments: readonly TeamAssignmentDto[];
  readonly totalPeriodXp: number;
  readonly totalCompletedLessons: number;
}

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

@Service()
export class M4Wave11ApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private url(path: string): string {
    return buildApiUrl(this.apiBaseUrl, path);
  }

  // Teams (#51 [X02])
  listMyTeams(): Observable<readonly TeamSummaryDto[]> {
    return this.http.get<readonly TeamSummaryDto[]>(this.url('/api/teams'));
  }

  createTeam(name: string, targetLanguage: string, seatLimit: number): Observable<TeamSummaryDto> {
    return this.http.post<TeamSummaryDto>(this.url('/api/teams'), { name, targetLanguage, seatLimit });
  }

  createInvite(teamId: string, email: string, expiresInHours = 72): Observable<TeamInviteCreatedDto> {
    return this.http.post<TeamInviteCreatedDto>(this.url(`/api/teams/${teamId}/invites`), { email, expiresInHours });
  }

  acceptInvite(token: string): Observable<TeamSummaryDto> {
    return this.http.post<TeamSummaryDto>(this.url('/api/team-invites/accept'), { token });
  }

  removeMember(teamId: string, userId: string): Observable<void> {
    return this.http.delete<void>(this.url(`/api/teams/${teamId}/members/${userId}`));
  }

  assignCourse(teamId: string, courseId: string, dueAtUtc: string | null = null): Observable<TeamAssignmentDto> {
    return this.http.post<TeamAssignmentDto>(this.url(`/api/teams/${teamId}/assignments`), { courseId, dueAtUtc });
  }

  getTeamProgress(teamId: string): Observable<TeamProgressDto> {
    return this.http.get<TeamProgressDto>(this.url(`/api/teams/${teamId}/progress`));
  }

  // Leaderboards & Challenges (#53 [X04])
  getLeaderboardPreference(targetLanguage = 'es'): Observable<LeaderboardPreferenceDto> {
    const params = new HttpParams().set('targetLanguage', targetLanguage);
    return this.http.get<LeaderboardPreferenceDto>(this.url('/api/me/leaderboard-preference'), { params });
  }

  updateLeaderboardPreference(targetLanguage: string, isOptedIn: boolean, publicAlias: string): Observable<LeaderboardPreferenceDto> {
    return this.http.put<LeaderboardPreferenceDto>(this.url('/api/me/leaderboard-preference'), {
      targetLanguage,
      isOptedIn,
      publicAlias,
    });
  }

  getLeaderboard(period: 'weekly' | 'monthly', scope: 'global' | 'team', targetLanguage = 'es', teamId?: string | null): Observable<LeaderboardResponseDto> {
    let params = new HttpParams().set('period', period).set('scope', scope).set('targetLanguage', targetLanguage);
    if (teamId) params = params.set('teamId', teamId);
    return this.http.get<LeaderboardResponseDto>(this.url('/api/leaderboards'), { params });
  }

  listTeamChallenges(teamId: string): Observable<readonly GroupChallengeDto[]> {
    return this.http.get<readonly GroupChallengeDto[]>(this.url(`/api/teams/${teamId}/challenges`));
  }

  createTeamChallenge(teamId: string, title: string, metric: 'xp' | 'lessons', targetValue: number, durationDays = 7): Observable<GroupChallengeDto> {
    return this.http.post<GroupChallengeDto>(this.url(`/api/teams/${teamId}/challenges`), {
      title,
      metric,
      targetValue,
      durationDays,
    });
  }
}
