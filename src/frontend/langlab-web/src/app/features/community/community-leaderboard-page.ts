import { I18nStore } from '../../core/i18n/i18n.store';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { learningDay } from '../../core/learning/learning-day';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../core/api/api-error.model';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LeaderboardApiService } from '../../core/community/leaderboard-api.service';
import { TeamsApiService } from '../../core/teams/teams-api.service';
import { SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStatCard, UiStateBox,
} from '../../shared/ui';

@Component({
  selector: 'll-community-leaderboard-page',
  imports: [
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiField,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiSelect,
    UiStatCard, UiStateBox,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'m4.communityTitle' | t"
        [subtitle]="'m4.communitySubtitle' | t"
      >
        <ll-icon headerIcon name="trending-up" [size]="22" />
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Privacy Opt-In Card (Default OFF #53 [X04]) -->
      @if (prefResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (prefResource.error()) {
        <ll-state-box kind="error" [title]="'common.errorGeneric' | t" [actionLabel]="'common.retry' | t" (action)="prefResource.reload()" />
      } @else {
      <ll-card>
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="space-y-1">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.leaderboardPrivacyTitle' | t }}
              </h2>
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'm4.leaderboardPrivacyDesc' | t }}
              </p>
            </div>
            <ll-badge [tone]="optedIn() ? 'success' : 'neutral'" [dot]="true">
              {{ (optedIn() ? 'm4.optedInBadge' : 'm4.optedOutBadge') | t }}
            </ll-badge>
          </div>

          <div class="grid gap-4 sm:grid-cols-12 items-end">
            <div class="sm:col-span-5">
              <ll-checkbox
                variant="switch"
                [(checked)]="optedIn"
                [label]="'m4.optInSwitchLabel' | t"
              />
            </div>
            <div class="sm:col-span-4">
              <ll-field [label]="'m4.publicAliasLabel' | t" fieldId="lb-alias">
                <ll-input inputId="lb-alias" size="sm" [(value)]="publicAlias" [placeholder]="'m4.publicAliasPlaceholder' | t" />
              </ll-field>
            </div>
            <div class="sm:col-span-3">
              <ll-button variant="primary" size="sm" [loading]="busy()" (clicked)="savePreference()">
                <ll-icon name="check" [size]="14" />
                {{ 'common.save' | t }}
              </ll-button>
            </div>
          </div>
        </div>
      </ll-card>
      }
      @if (teamsResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (teamsResource.error()) {
        <ll-state-box kind="error" [title]="'common.errorGeneric' | t" [actionLabel]="'common.retry' | t" (action)="teamsResource.reload()" />
      }

      <!-- Period & Scope Controls + League KPI -->
      @if (boardResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (boardResource.error()) {
        <ll-state-box kind="error" [title]="'common.errorGeneric' | t" [actionLabel]="'common.retry' | t" (action)="boardResource.reload()" />
      } @else if (board(); as b) {
        <div class="grid gap-4 sm:grid-cols-3">
          <ll-stat-card [value]="b.currentUserLeague" [label]="'m4.currentLeagueKpi' | t" tone="primary">
            <ll-icon statIcon name="flame" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="b.currentUserRank ? '#' + b.currentUserRank : '—'" [label]="'m4.currentRankKpi' | t" tone="warm">
            <ll-icon statIcon name="trending-up" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="b.entries.length" [label]="'m4.participantsKpi' | t" tone="success">
            <ll-icon statIcon name="users" [size]="20" />
          </ll-stat-card>
        </div>

        <ll-card>
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-3">
              <div class="flex items-center gap-2">
                <ll-button size="sm" [variant]="period() === 'weekly' ? 'primary' : 'secondary'" (clicked)="period.set('weekly')">
                  {{ 'm4.weeklyTab' | t }}
                </ll-button>
                <ll-button size="sm" [variant]="period() === 'monthly' ? 'primary' : 'secondary'" (clicked)="period.set('monthly')">
                  {{ 'm4.monthlyTab' | t }}
                </ll-button>
              </div>
              <div class="w-48">
                <ll-select size="sm" [options]="scopeOptions()" [(value)]="scopeSelection" />
              </div>
            </div>

            <div class="space-y-2">
              @for (row of b.entries; track row.userId) {
                <div
                  class="flex items-center justify-between gap-3 rounded-xl border p-3 text-sm"
                  [class]="row.isCurrentUser ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/30' : 'border-[var(--color-border)]'"
                >
                  <div class="flex items-center gap-3 min-w-0">
                    <span class="inline-flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-[var(--color-surface-subtle)] text-xs font-extrabold">
                      {{ row.rank }}
                    </span>
                    <div class="min-w-0">
                      <div class="font-bold text-[var(--color-text-primary)] truncate">
                        {{ row.publicAlias }}
                        @if (row.isCurrentUser) {
                          <ll-badge tone="primary">{{ 'controls.you' | t }}</ll-badge>
                        }
                      </div>
                      <div class="text-[11px] text-[var(--color-text-secondary)]">{{ row.league }}</div>
                    </div>
                  </div>
                  <ll-badge tone="primary">{{ row.periodXp }} XP</ll-badge>
                </div>
              } @empty {
                <p class="py-8 text-center text-sm text-[var(--color-text-muted)]">
                  {{ 'm4.leaderboardEmptyHint' | t }}
                </p>
              }
            </div>
          </div>
        </ll-card>
      }
    </section>
  `,
})
export class CommunityLeaderboardPage {
  private readonly i18n = inject(I18nStore);
  private readonly leaderboardApi = inject(LeaderboardApiService);
  private readonly teamsApi = inject(TeamsApiService);
  private readonly session = inject(SessionStore);

  protected readonly lang = computed(() => this.session.user()?.activeTargetLanguage ?? 'es');
  private readonly owner = computed(() => ({ language: this.lang(), session: this.session.sessionGeneration() }));
  private readonly day = learningDay();
  protected readonly period = signal<'weekly' | 'monthly'>('weekly');
  protected readonly scopeSelection = linkedSignal({ source: this.owner, computation: (): string => 'global' });
  protected readonly busy = signal(false);
  protected readonly feedback = linkedSignal({ source: this.owner, computation: (): string | null => null });
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly prefResource = rxResource({
    params: this.owner,
    stream: ({ params }) => this.leaderboardApi.getLeaderboardPreference(params.language),
  });
  private readonly preference = computed(() => this.prefResource.hasValue() ? this.prefResource.value() : null);
  protected readonly optedIn = linkedSignal(() => this.preference()?.isOptedIn ?? false);
  protected readonly publicAlias = linkedSignal(() => this.preference()?.publicAlias ?? '');
  protected readonly teamsResource = rxResource({
    params: this.owner, stream: () => this.teamsApi.listMyTeams(),
  });

  protected readonly scopeOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'global', label: 'Global (Opt-In)' },
    ...(this.teamsResource.hasValue() ? this.teamsResource.value() : []).map((t) => ({
      value: `team:${t.id}`,
      label: `Team: ${t.name}`,
    })),
  ]);

  protected readonly boardResource = rxResource({
    params: () => ({
      period: this.period(),
      scopeRaw: this.scopeSelection(),
      lang: this.lang(), day: this.day(), session: this.session.sessionGeneration(),
    }),
    stream: ({ params }) => {
      const isTeam = params.scopeRaw.startsWith('team:');
      const scope: 'global' | 'team' = isTeam ? 'team' : 'global';
      const teamId = isTeam ? params.scopeRaw.slice(5) : null;
      return this.leaderboardApi.getLeaderboard(params.period, scope, params.lang, teamId);
    },
  });

  protected readonly board = computed(() => {
    if (!this.boardResource.hasValue()) return null;
    const board = this.boardResource.value();
    if (board.targetLanguage !== this.lang()) return null;
    if (board.isCurrentUserOptedIn && this.preference()?.isOptedIn) return board;
    return { ...board, currentUserRank: null, entries: board.entries.filter(row => !row.isCurrentUser) };
  });

  protected async savePreference(): Promise<void> {
    const owner = this.owner();
    if (this.busy() || !this.preference()) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(
        this.leaderboardApi.updateLeaderboardPreference(this.lang(), this.optedIn(), this.publicAlias().trim()),
      );
      if (owner !== this.owner()) return;
      this.prefResource.set(updated);
      this.boardResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(
        updated.isOptedIn
          ? this.i18n.translate('notices.leaderOn', { alias: updated.publicAlias })
          : this.i18n.translate('notices.leaderOff'),
      );
    } catch (err: unknown) {
      if (owner !== this.owner()) return;
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(err, 'Failed to save preference.'));
    } finally {
      this.busy.set(false);
    }
  }
}
