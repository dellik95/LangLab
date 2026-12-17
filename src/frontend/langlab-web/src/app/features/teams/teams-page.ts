import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { TeamsApiService, TeamSummaryDto } from '../../core/teams/teams-api.service';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { UiAlert, UiButton, UiCard, UiField, UiIcon, UiInput, UiPageHeader, UiStatCard, UiStateBox } from '../../shared/ui';
import { TeamList } from './team-list';
import { TeamMembers } from './team-members';
import { TeamAssignments } from './team-assignments';
import { TeamChallenges } from './team-challenges';

const DEFAULT_SEATS = 10;

@Component({
  selector: 'll-teams-page',
  imports: [TranslatePipe, UiAlert, UiButton, UiCard, UiField, UiIcon, UiInput, UiPageHeader, UiStatCard, UiStateBox,
    TeamList, TeamMembers, TeamAssignments, TeamChallenges],
  templateUrl: './teams-page.html',
})
export class TeamsPage {
  private readonly i18n = inject(I18nStore);
  private readonly teamsApi = inject(TeamsApiService);
  private readonly session = inject(SessionStore);
  protected readonly canCreate = computed(() => this.session.hasEntitlement(ENTITLEMENT_KEYS.teamManage));
  private readonly context = this.session.learningContext;
  protected readonly newTeamName = linkedSignal({ source: this.context, computation: () => '' });
  protected readonly newTeamSeats = linkedSignal({ source: this.context, computation: () => String(DEFAULT_SEATS) });
  protected readonly acceptToken = linkedSignal({ source: this.context, computation: () => '' });
  private readonly selectedTeamId = linkedSignal({ source: this.context, computation: (): string | null => null });
  protected readonly busy = linkedSignal({ source: this.context, computation: () => false });
  protected readonly feedback = linkedSignal({ source: this.context, computation: (): string | null => null });
  protected readonly feedbackTone = signal<'success' | 'error'>('success');

  protected readonly teamsResource = rxResource({
    params: () => this.session.sessionGeneration(), stream: () => this.teamsApi.listMyTeams(),
  });
  protected readonly teams = computed(() => this.teamsResource.hasValue() ? this.teamsResource.value() : []);
  protected readonly activeTeamId = computed(() =>
    this.teams().find(team => team.id === this.selectedTeamId())?.id ?? this.teams()[0]?.id ?? null);
  protected readonly progressResource = rxResource({
    params: () => this.activeTeamId() ?? undefined,
    stream: ({ params }) => this.teamsApi.getTeamProgress(params),
  });
  protected readonly progress = computed(() => this.progressResource.hasValue() &&
    this.progressResource.value().team.id === this.activeTeamId() ? this.progressResource.value() : null);

  protected selectTeam(id: string) {
    if (!this.teams().some(team => team.id === id)) return;
    this.feedback.set(null);
    this.selectedTeamId.set(id);
  }

  protected refreshTeam() {
    this.teamsResource.reload();
    this.progressResource.reload();
  }

  protected createTeam() {
    const name = this.newTeamName().trim();
    const seats = Number(this.newTeamSeats());
    if (!this.canCreate() || !name || !Number.isInteger(seats) || seats <= 0) return;
    return this.join(() => firstValueFrom(this.teamsApi.createTeam(name, this.context()!.language, seats)), false);
  }

  protected acceptInvite() {
    const token = this.acceptToken().trim();
    if (!token) return;
    return this.join(() => firstValueFrom(this.teamsApi.acceptInvite(token)), true);
  }

  private async join(command: () => Promise<TeamSummaryDto>, invited: boolean) {
    const context = this.context();
    if (this.busy() || !context) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const team = await command();
      if (context !== this.context()) return;
      if (invited) this.acceptToken.set('');
      else this.newTeamName.set('');
      this.selectedTeamId.set(team.id);
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate(invited ? 'notices.joined' : 'notices.team', { name: team.name, count: team.seatLimit }));
    } catch (error) {
      if (context !== this.context()) return;
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      if (context === this.context()) {
        this.busy.set(false);
        this.teamsResource.reload();
      }
    }
  }
}
