import { Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiInput, UiSelect, UiStateBox } from '../../shared/ui';
import { TeamPanel } from './team-panel';
import { rxResource } from '@angular/core/rxjs-interop';
import { TeamChallengesApiService } from '../../core/teams/team-challenges-api.service';

const DEFAULT_XP_GOAL = 500;
const CHALLENGE_DAYS = 7;
@Component({
  selector: 'll-team-challenges',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiInput, UiSelect, UiStateBox],
  host: { class: 'contents' },
  templateUrl: './team-challenges.html',
})
export class TeamChallenges extends TeamPanel {
  private readonly api = inject(TeamChallengesApiService);
  protected readonly challengeTitle = signal('');
  protected readonly challengeMetric = signal('xp');
  protected readonly challengeTarget = signal(String(DEFAULT_XP_GOAL));
  protected readonly metricOptions = computed(() => [
    { value: 'xp', label: 'XP' },
    { value: 'lessons', label: this.i18n.translate('progress.lessonsShort') },
  ]);
  protected readonly list = rxResource({
    params: () => this.progress().team.id, stream: ({ params }) => this.api.listTeamChallenges(params),
  });
  protected readonly challenges = computed(() => this.list.hasValue() ? this.list.value() : []);
  protected createChallenge() {
    const title = this.challengeTitle().trim();
    const metric = this.challengeMetric() === 'lessons' ? 'lessons' : 'xp';
    const target = Number(this.challengeTarget());
    if (!title || !Number.isInteger(target) || target <= 0) return;
    return this.run(team => firstValueFrom(this.api.createTeamChallenge(team, title, metric, target, CHALLENGE_DAYS)), () => {
      this.challengeTitle.set('');
      this.list.reload();
      return this.i18n.translate('notices.challenge');
    });
  }
}
