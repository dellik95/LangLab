import { Component, computed, inject, linkedSignal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { StudyPlanApi } from '../../../core/ai/study-plan-api.service';
import type { StudyPlanItemDto } from '../../../core/ai/ai.models';
import { ENTITLEMENT_KEYS, SessionStore } from '../../../core/session/session.store';
import { learningDay } from '../../../core/learning/learning-day';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiStateBox, UiCard, UiLink, UiBadge, UiIcon, UiCheckbox, UiAlert } from '../../../shared/ui';

@Component({
  selector: 'll-dashboard-plan',
  imports: [TranslatePipe, RouterLink, UiStateBox, UiCard, UiLink, UiBadge, UiIcon, UiCheckbox, UiAlert],
  host: { class: 'contents' },
  templateUrl: './dashboard-plan.html',
})
export class DashboardPlan {
  private readonly api = inject(StudyPlanApi);
  private readonly session = inject(SessionStore);
  private readonly day = learningDay();
  protected readonly plan = rxResource({
    params: () => {
      const owner = this.session.learningContext();
      return owner && this.session.isAuthenticated() && this.session.hasEntitlement(ENTITLEMENT_KEYS.aiTutor)
        ? { owner, day: this.day() }
        : undefined;
    },
    stream: ({ params }) => this.api.getCurrentStudyPlan(params.owner.language),
  });
  protected readonly activeStudyPlan = computed(() => this.plan.hasValue() ? this.plan.value().activePlan : null);
  protected readonly togglingPlanItemId = linkedSignal({ source: this.session.learningContext, computation: (): string | null => null });
  protected readonly saveFailed = linkedSignal({ source: this.session.learningContext, computation: () => false });
  protected readonly todayStudyPlanItems = computed<readonly StudyPlanItemDto[]>(() => {
    const plan = this.activeStudyPlan();
    if (!plan || plan.items.length === 0) return [];
    const todayIso = this.day();
    const todayMatches = plan.items.filter((i) => i.scheduledDate.startsWith(todayIso));
    return todayMatches.length > 0 ? todayMatches : plan.items.filter((i) => !i.isCompleted).slice(0, 3);
  });

  protected async togglePlanItem(item: StudyPlanItemDto) {
    const plan = this.activeStudyPlan();
    if (!plan || this.togglingPlanItemId()) return;
    this.togglingPlanItemId.set(item.id);
    this.saveFailed.set(false);
    try {
      const updated = await firstValueFrom(this.api.toggleStudyPlanItem(item.id));
      if (this.activeStudyPlan() !== plan || !this.plan.hasValue()) return;
      this.plan.set({ ...this.plan.value(), activePlan: { ...plan, items: plan.items.map(i => i.id === updated.id ? updated : i) } });
    } catch {
      if (this.activeStudyPlan() === plan) this.saveFailed.set(true);
    } finally {
      if (this.togglingPlanItemId() === item.id) this.togglingPlanItemId.set(null);
    }
  }
}
