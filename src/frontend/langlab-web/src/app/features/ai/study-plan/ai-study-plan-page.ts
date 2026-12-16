import { rxResource } from '@angular/core/rxjs-interop';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  StudyPlanDto,
  StudyPlanItemDto,
  StudyPlansOverviewDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiIcon,
  UiStateBox,
} from '../../../shared/ui';
import { AiToolsNav } from '../components/ai-tools-nav';

export interface StudyPlanDayGroup {
  readonly dayIndex: number;
  readonly scheduledDate: string;
  readonly totalMinutes: number;
  readonly items: readonly StudyPlanItemDto[];
}

@Component({
  selector: 'll-ai-study-plan-page',
  imports: [
    AiToolsNav,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiStateBox,
  ],
  templateUrl: './ai-study-plan-page.html',
})
export class AiStudyPlanPage {
  protected readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );

  protected readonly levels = this.languageStore.levels;
  protected readonly minuteOptions = this.languageStore.dailyMinutes;

  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly selectedMinutes = this.languageStore.dailyMinutesSelection();
  protected readonly focusGoal = signal('');

  private readonly content = rxResource({
    params: () => this.language() || undefined,
    stream: ({ params }) => this.aiApi.getCurrentStudyPlan(params),
  });
  protected readonly overview = linkedSignal<StudyPlansOverviewDto>(() =>
    this.content.hasValue() ? this.content.value() : { activePlan: null, draftPlan: null });
  protected readonly viewingTab = linkedSignal<'active' | 'draft'>(() =>
    this.content.hasValue() && this.content.value().activePlan ? 'active' : 'draft');

  protected readonly loading = this.content.isLoading;
  protected readonly generating = signal(false);
  protected readonly accepting = signal(false);
  private readonly commandError = signal<string | null>(null);
  protected readonly errorMessage = computed(() => this.commandError() ??
    (this.content.error() ? this.i18n.translate('common.errorGeneric') : null));
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  protected readonly displayedPlan = computed<StudyPlanDto | null>(() => {
    const ov = this.overview();
    if (this.viewingTab() === 'draft' && ov.draftPlan) {
      return ov.draftPlan;
    }
    return ov.activePlan ?? ov.draftPlan;
  });

  protected readonly dayGroups = computed<readonly StudyPlanDayGroup[]>(() => {
    const plan = this.displayedPlan();
    if (!plan) return [];

    const map = new Map<number, StudyPlanItemDto[]>();
    for (const item of plan.items) {
      const list = map.get(item.dayIndex) ?? [];
      list.push(item);
      map.set(item.dayIndex, list);
    }

    return Array.from(map.entries())
      .sort(([a], [b]) => a - b)
      .map(([dayIndex, items]) => ({
        dayIndex,
        scheduledDate: items[0]?.scheduledDate ?? '',
        totalMinutes: items.reduce((sum, i) => sum + i.minutes, 0),
        items,
      }));
  });

  protected readonly completedCount = computed(
    () => this.displayedPlan()?.items.filter((i) => i.isCompleted).length ?? 0,
  );

  protected readonly totalItemsCount = computed(
    () => this.displayedPlan()?.items.length ?? 0,
  );

  protected onFocusGoalInput(event: Event): void {
    this.focusGoal.set((event.target as HTMLInputElement).value);
  }

  protected readonly canGenerate = computed(() => !!this.languageStore.data() && !!this.language() &&
    !!this.selectedLevel() && !this.generating());

  protected async onGenerate(): Promise<void> {
    if (!this.canGenerate()) return;
    this.generating.set(true);
    this.commandError.set(null);
    this.errorTraceId.set(null);
    this.infoBanner.set(null);

    try {
      const ov = await firstValueFrom(
        this.aiApi.generateStudyPlan({
          targetLanguage: this.language(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.selectedLevel(),
          dailyMinutesOverride: this.selectedMinutes(),
          focusGoal: this.focusGoal().trim() || null,
        }),
      );
      this.overview.set(ov);
      if (ov.draftPlan) {
        this.viewingTab.set('draft');
      }
      this.infoBanner.set(this.i18n.translate('ai.planGeneratedNotice'));
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.generating.set(false);
    }
  }

  protected async onAcceptDraft(planId: string): Promise<void> {
    if (this.accepting()) return;
    this.accepting.set(true);
    this.commandError.set(null);
    this.errorTraceId.set(null);

    try {
      const ov = await firstValueFrom(this.aiApi.acceptStudyPlan(planId));
      this.overview.set(ov);
      this.viewingTab.set('active');
      this.infoBanner.set(this.i18n.translate('ai.planAcceptedNotice'));
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.accepting.set(false);
    }
  }

  protected async onToggleItem(item: StudyPlanItemDto): Promise<void> {
    try {
      const updated = await firstValueFrom(this.aiApi.toggleStudyPlanItem(item.id));
      this.overview.update((ov) => ({
        activePlan: this.replaceItem(ov.activePlan, updated),
        draftPlan: this.replaceItem(ov.draftPlan, updated),
      }));
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected activityIcon(type: string): string {
    switch (type) {
      case 'lesson':
        return '📘';
      case 'vocabulary':
        return 'Aa';
      case 'roleplay':
        return '💬';
      case 'grammar':
        return '🧩';
      case 'ai_tutor':
        return '✨';
      default:
        return '🎯';
    }
  }

  private replaceItem(plan: StudyPlanDto | null, updated: StudyPlanItemDto): StudyPlanDto | null {
    if (!plan) return null;
    if (!plan.items.some((i) => i.id === updated.id)) return plan;
    return {
      ...plan,
      items: plan.items.map((i) => (i.id === updated.id ? updated : i)),
    };
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.commandError.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.commandError.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }
}
