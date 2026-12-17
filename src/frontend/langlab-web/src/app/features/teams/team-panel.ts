import { computed, DestroyRef, Directive, inject, input, output, signal } from '@angular/core';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { I18nStore } from '../../core/i18n/i18n.store';
import { extractApiError } from '../../core/api/api-error.model';
import { TeamsApiService, TeamProgressDto } from '../../core/teams/teams-api.service';

@Directive()
export abstract class TeamPanel {
  readonly progress = input.required<TeamProgressDto>();
  readonly changed = output<void>();
  protected readonly i18n = inject(I18nStore);
  protected readonly teamsApi = inject(TeamsApiService);
  protected readonly destroy = inject(DestroyRef);
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error'>('success');
  private readonly session = inject(SessionStore);
  protected readonly canManage = computed(() => !this.progress().isReadOnly &&
    this.session.hasEntitlement(ENTITLEMENT_KEYS.teamManage) &&
    ['Owner', 'Manager'].includes(this.progress().team.myRole));

  protected async run<T>(write: (teamId: string) => Promise<T>, apply: (result: T) => string | null) {
    if (!this.canManage() || this.busy()) return;
    const team = this.progress().team;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const result = await write(team.id);
      if (this.destroy.destroyed || team.id !== this.progress().team.id || !this.canManage()) return;
      this.feedbackTone.set('success');
      this.feedback.set(apply(result));
    } catch (error) {
      if (this.destroy.destroyed) return;
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally { this.busy.set(false); }
  }
}
