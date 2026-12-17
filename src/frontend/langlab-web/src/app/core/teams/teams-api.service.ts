import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';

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
  readonly isReadOnly: boolean;
  readonly team: TeamSummaryDto;
  readonly members: readonly TeamMemberDto[];
  readonly assignments: readonly TeamAssignmentDto[];
  readonly totalPeriodXp: number;
  readonly totalCompletedLessons: number;
}

const DEFAULT_INVITE_LIFETIME_HOURS = 72;

@Service()
export class TeamsApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  listMyTeams(): Observable<readonly TeamSummaryDto[]> {
    return this.http.get<readonly TeamSummaryDto[]>(this.url(API_ROUTES.teams));
  }

  createTeam(name: string, targetLanguage: string, seatLimit: number): Observable<TeamSummaryDto> {
    return this.http.post<TeamSummaryDto>(this.url(API_ROUTES.teams), { name, targetLanguage, seatLimit });
  }

  createInvite(teamId: string, email: string, expiresInHours = DEFAULT_INVITE_LIFETIME_HOURS): Observable<TeamInviteCreatedDto> {
    return this.http.post<TeamInviteCreatedDto>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/invites`), { email, expiresInHours });
  }

  acceptInvite(token: string): Observable<TeamSummaryDto> {
    return this.http.post<TeamSummaryDto>(this.url(API_ROUTES.acceptTeamInvite), { token });
  }

  removeMember(teamId: string, userId: string): Observable<void> {
    return this.http.delete<void>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/members/${encodeURIComponent(userId)}`));
  }

  assignCourse(teamId: string, courseId: string, dueAtUtc: string | null = null): Observable<TeamAssignmentDto> {
    return this.http.post<TeamAssignmentDto>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/assignments`), { courseId, dueAtUtc });
  }

  getTeamProgress(teamId: string): Observable<TeamProgressDto> {
    return this.http.get<TeamProgressDto>(this.url(`${API_ROUTES.teams}/${encodeURIComponent(teamId)}/progress`));
  }
}
