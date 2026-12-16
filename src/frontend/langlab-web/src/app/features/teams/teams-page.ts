import { rxResource } from '@angular/core/rxjs-interop';
import { TeamCourses } from '../../core/teams/team-courses';
import { I18nStore } from '../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, resource, signal } from '@angular/core';
import { extractApiError } from '../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { TeamsApiService, TeamInviteCreatedDto } from '../../core/teams/teams-api.service';
import { TeamChallengesApiService } from '../../core/teams/team-challenges-api.service';
import { SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStatCard,
} from '../../shared/ui';

@Component({
  selector: 'll-teams-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiSelect,
    UiStatCard,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'m4.teamsTitle' | t"
        [subtitle]="'m4.teamsSubtitle' | t"
      >
        <ll-icon headerIcon name="users" [size]="22" />
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Create Team + Accept Invite -->
      <div class="grid gap-5 lg:grid-cols-2">
        <ll-card>
          <div class="space-y-4">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="plus" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.createTeamTitle' | t }}
            </h2>
            <div class="grid gap-3 sm:grid-cols-3">
              <div class="sm:col-span-2">
                <ll-field [label]="'m4.teamNameLabel' | t" fieldId="team-name">
                  <ll-input inputId="team-name" size="sm" [(value)]="newTeamName" [placeholder]="'m4.teamNamePlaceholder' | t" />
                </ll-field>
              </div>
              <ll-field [label]="'m4.seatLimitLabel' | t" fieldId="team-seats">
                <ll-input inputId="team-seats" size="sm" type="number" [(value)]="newTeamSeats" />
              </ll-field>
            </div>
            <ll-button variant="primary" size="sm" [loading]="busy()" [disabled]="newTeamName().trim().length < 2" (clicked)="createTeam()">
              <ll-icon name="users" [size]="14" />
              {{ 'm4.createTeamBtn' | t }}
            </ll-button>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-4">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="key" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.acceptInviteTitle' | t }}
            </h2>
            <ll-field [label]="'m4.inviteTokenLabel' | t" fieldId="invite-token">
              <ll-input inputId="invite-token" size="sm" [(value)]="acceptToken" [placeholder]="'m4.inviteTokenPlaceholder' | t" />
            </ll-field>
            <ll-button variant="secondary" size="sm" [loading]="busy()" [disabled]="!acceptToken().trim()" (clicked)="acceptInvite()">
              <ll-icon name="check" [size]="14" />
              {{ 'm4.joinTeamBtn' | t }}
            </ll-button>
          </div>
        </ll-card>
      </div>

      <!-- Team Switcher & Detail -->
      @if (teams().length > 0) {
        <div class="flex flex-wrap items-center gap-2">
          @for (team of teams(); track team.id) {
            <ll-button
              size="sm"
              [variant]="selectedTeamId() === team.id ? 'primary' : 'secondary'"
              (clicked)="selectTeam(team.id)"
            >
              <span>{{ team.name }}</span>
              <span class="opacity-75">({{ team.activeMemberCount }}/{{ team.seatLimit }})</span>
            </ll-button>
          }
        </div>
      }

      @if (progress(); as p) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="p.team.activeMemberCount + ' / ' + p.team.seatLimit" [label]="'m4.seatsUsedKpi' | t" tone="primary">
            <ll-icon statIcon name="users" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="p.totalPeriodXp + ' XP'" [label]="'m4.teamXpKpi' | t" tone="warm">
            <ll-icon statIcon name="bolt" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="p.totalCompletedLessons" [label]="'m4.teamLessonsKpi' | t" tone="success">
            <ll-icon statIcon name="check-circle" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="p.assignments.length" [label]="'m4.teamAssignmentsKpi' | t" tone="sky">
            <ll-icon statIcon name="book-open" [size]="20" />
          </ll-stat-card>
        </div>

        <div class="grid gap-5 lg:grid-cols-12">
          <!-- Members & Invite -->
          <div class="lg:col-span-7 space-y-5">
            <ll-card>
              <div class="space-y-4">
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <h3 class="text-base font-extrabold text-[var(--color-text-primary)]">
                    {{ 'm4.teamMembersTitle' | t }}
                  </h3>
                  <ll-badge tone="primary">{{ p.team.myRole }}</ll-badge>
                </div>

                @if (p.team.myRole === 'Owner' || p.team.myRole === 'Manager') {
                  <div class="flex flex-wrap items-end gap-2 pb-3 border-b border-[var(--color-border)]">
                    <div class="flex-1 min-w-[200px]">
                      <ll-input size="sm" [(value)]="inviteEmail" [placeholder]="'m4.inviteEmailPlaceholder' | t" icon="mail" />
                    </div>
                    <ll-button size="sm" variant="primary" [loading]="busy()" [disabled]="!inviteEmail().includes('@')" (clicked)="sendInvite()">
                      <ll-icon name="plus" [size]="14" />
                      {{ 'm4.sendInviteBtn' | t }}
                    </ll-button>
                  </div>
                }

                @if (createdInvite(); as inv) {
                  <div class="rounded-xl border border-[var(--color-primary)]/30 bg-[var(--color-primary-soft)]/30 p-3 space-y-1 text-xs">
                    <div class="font-bold text-[var(--color-text-primary)]">{{ 'm4.inviteReadyLabel' | t }} ({{ inv.email }})</div>
                    <div class="font-mono break-all text-[var(--color-primary)]">{{ inv.rawToken }}</div>
                  </div>
                }

                <div class="space-y-2">
                  @for (m of p.members; track m.userId) {
                    <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] p-3 text-xs">
                      <div>
                        <div class="font-bold text-[var(--color-text-primary)]">{{ m.displayName }}</div>
                        <div class="text-[var(--color-text-secondary)]">{{ m.email }} · {{ m.joinedAtUtc | date: 'shortDate' : undefined : formatLocale() }}</div>
                      </div>
                      <div class="flex items-center gap-2">
                        <ll-badge tone="neutral">{{ m.role }}</ll-badge>
                        <ll-badge tone="primary">{{ m.periodXp }} XP</ll-badge>
                        <ll-badge tone="success">{{ m.completedLessons }} {{ 'progress.lessonsShort' | t }}</ll-badge>
                        @if ((p.team.myRole === 'Owner' || p.team.myRole === 'Manager') && m.role !== 'Owner') {
                          <ll-button size="sm" variant="ghost" [disabled]="busy()" (clicked)="removeMember(m.userId)">
                            <ll-icon name="trash" [size]="14" />
                          </ll-button>
                        }
                      </div>
                    </div>
                  }
                </div>
              </div>
            </ll-card>
          </div>

          <!-- Course Assignments & Group Challenges -->
          <div class="lg:col-span-5 space-y-5">
            <ll-card>
              <div class="space-y-4">
                <h3 class="text-base font-extrabold text-[var(--color-text-primary)]">
                  {{ 'm4.teamAssignmentsTitle' | t }}
                </h3>
                @if (p.team.myRole === 'Owner' || p.team.myRole === 'Manager') {
                  <div class="flex items-end gap-2">
                    <div class="flex-1">
                      @if (coursesResource.error()) {
                        <ll-button variant="secondary" (clicked)="coursesResource.reload()">{{ 'common.retry' | t }}</ll-button>
                      } @else {
                        <ll-select size="sm" [options]="courseOptions()" [(value)]="selectedCourseId" />
                      }
                    </div>
                    <ll-button size="sm" variant="primary" [loading]="busy()" [disabled]="!selectedCourseId()" (clicked)="assignCourse()">
                      {{ 'common.add' | t }}
                    </ll-button>
                  </div>
                }

                <div class="space-y-2">
                  @for (a of p.assignments; track a.id) {
                    <div class="rounded-xl border border-[var(--color-border)] p-3 text-xs flex items-center justify-between gap-2">
                      <div>
                        <div class="font-bold text-[var(--color-text-primary)]">{{ a.courseTitle }}</div>
                        <div class="text-[var(--color-text-secondary)]">{{ a.levelCode }}</div>
                      </div>
                      <ll-badge tone="success">{{ a.assignedMembersCompleted }} / {{ a.totalActiveMembers }}</ll-badge>
                    </div>
                  } @empty {
                    <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
                  }
                </div>
              </div>
            </ll-card>

            <ll-card>
              <div class="space-y-4">
                <h3 class="text-base font-extrabold text-[var(--color-text-primary)]">
                  {{ 'm4.groupChallengesTitle' | t }}
                </h3>
                @if (p.team.myRole === 'Owner' || p.team.myRole === 'Manager') {
                  <div class="space-y-2">
                    <ll-input size="sm" [(value)]="challengeTitle" [placeholder]="'m4.challengeTitlePlaceholder' | t" />
                    <div class="grid grid-cols-2 gap-2">
                      <ll-select size="sm" [options]="metricOptions" [(value)]="challengeMetric" />
                      <ll-input size="sm" type="number" [(value)]="challengeTarget" />
                    </div>
                    <ll-button size="sm" variant="primary" [loading]="busy()" [disabled]="challengeTitle().trim().length < 3" (clicked)="createChallenge()">
                      <ll-icon name="target" [size]="14" />
                      {{ 'm4.createChallengeBtn' | t }}
                    </ll-button>
                  </div>
                }

                <div class="space-y-2">
                  @for (ch of challenges(); track ch.id) {
                    <div class="rounded-xl border border-[var(--color-border)] p-3 space-y-2 text-xs">
                      <div class="flex items-center justify-between gap-2">
                        <span class="font-bold text-[var(--color-text-primary)]">{{ ch.title }}</span>
                        <ll-badge [tone]="ch.isActive ? 'success' : 'neutral'">
                          {{ ch.currentValue }} / {{ ch.targetValue }} {{ ch.metric.toUpperCase() }}
                        </ll-badge>
                      </div>
                      <div class="h-2 w-full rounded-full bg-[var(--color-surface-subtle)] overflow-hidden">
                        <div class="h-full rounded-full bg-[var(--color-primary)]" [style.width.%]="ch.progressPercent"></div>
                      </div>
                    </div>
                  } @empty {
                    <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
                  }
                </div>
              </div>
            </ll-card>
          </div>
        </div>
      }
    </section>
  `,
})
export class TeamsPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly teamsApi = inject(TeamsApiService);
  private readonly teamChallengesApi = inject(TeamChallengesApiService);
  private readonly teamCourses = inject(TeamCourses);
  private readonly session = inject(SessionStore);

  protected readonly newTeamName = signal('');
  protected readonly newTeamSeats = signal('10');
  protected readonly acceptToken = signal('');
  protected readonly selectedTeamId = signal<string | null>(null);
  protected readonly inviteEmail = signal('');
  protected readonly createdInvite = signal<TeamInviteCreatedDto | null>(null);
  protected readonly challengeTitle = signal('');
  protected readonly challengeMetric = signal('xp');
  protected readonly challengeTarget = signal('500');
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly metricOptions: readonly UiSelectOption[] = [
    { value: 'xp', label: 'XP' },
    { value: 'lessons', label: 'Lessons' },
  ];

  private readonly teamsResource = resource({
    loader: () => firstValueFrom(this.teamsApi.listMyTeams()),
  });

  protected readonly teams = computed(() => this.teamsResource.value() ?? []);
  protected readonly activeTeamId = computed(() => this.selectedTeamId() ?? this.teams()[0]?.id ?? null);

  private readonly progressResource = resource({
    params: () => this.activeTeamId(),
    loader: ({ params }) => (params ? firstValueFrom(this.teamsApi.getTeamProgress(params)) : Promise.resolve(null)),
  });

  private readonly challengesResource = resource({
    params: () => this.activeTeamId(),
    loader: ({ params }) => (params ? firstValueFrom(this.teamChallengesApi.listTeamChallenges(params)) : Promise.resolve([])),
  });

  protected readonly progress = computed(() => this.progressResource.value() ?? null);
  protected readonly challenges = computed(() => this.challengesResource.value() ?? []);

  protected readonly selectedCourseId = linkedSignal(() => {
    this.activeTeamId();
    return '';
  });
  protected readonly coursesResource = rxResource({
    params: () => {
      const team = this.teams().find(item => item.id === this.activeTeamId());
      return team && (team.myRole === 'Owner' || team.myRole === 'Manager')
        ? { teamId: team.id, language: team.targetLanguage } : undefined;
    },
    stream: ({ params }) => this.teamCourses.forLanguage(params.language),
  });

  protected readonly courseOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value() : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: c.levelCode,
    })),
  );

  protected selectTeam(id: string): void {
    this.selectedTeamId.set(id);
    this.createdInvite.set(null);
  }

  protected async createTeam(): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const seats = Math.max(1, Number(this.newTeamSeats()) || 10);
      const created = await firstValueFrom(
        this.teamsApi.createTeam(this.newTeamName().trim(), this.session.user()?.activeTargetLanguage ?? 'es', seats),
      );
      this.newTeamName.set('');
      this.selectedTeamId.set(created.id);
      this.teamsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.team', { name: created.name, count: created.seatLimit }));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async sendInvite(): Promise<void> {
    const teamId = this.activeTeamId();
    if (!teamId) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const inv = await firstValueFrom(this.teamsApi.createInvite(teamId, this.inviteEmail().trim()));
      this.createdInvite.set(inv);
      this.inviteEmail.set('');
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.invite', { email: inv.email }));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async acceptInvite(): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const team = await firstValueFrom(this.teamsApi.acceptInvite(this.acceptToken().trim()));
      this.acceptToken.set('');
      this.selectedTeamId.set(team.id);
      this.teamsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.joined', { name: team.name }));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async removeMember(userId: string): Promise<void> {
    const teamId = this.activeTeamId();
    if (!teamId) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.teamsApi.removeMember(teamId, userId));
      this.progressResource.reload();
      this.teamsResource.reload();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async assignCourse(): Promise<void> {
    const teamId = this.activeTeamId();
    const courseId = this.selectedCourseId();
    if (!teamId || !courseId || !this.courseOptions().some(item => item.value === courseId)) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.teamsApi.assignCourse(teamId, courseId));
      this.progressResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.assigned'));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async createChallenge(): Promise<void> {
    const teamId = this.activeTeamId();
    if (!teamId) return;
    this.busy.set(true);
    try {
      await firstValueFrom(
        this.teamChallengesApi.createTeamChallenge(
          teamId,
          this.challengeTitle().trim(),
          this.challengeMetric() === 'lessons' ? 'lessons' : 'xp',
          Math.max(1, Number(this.challengeTarget()) || 500),
          7,
        ),
      );
      this.challengeTitle.set('');
      this.challengesResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.challenge'));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, 'Operation failed.'));
  }
}
