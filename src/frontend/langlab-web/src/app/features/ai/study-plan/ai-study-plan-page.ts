import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  CefrLevel,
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
export class AiStudyPlanPage implements OnInit {
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly levels: readonly CefrLevel[] = ['A1', 'A2', 'B1', 'B2'];
  protected readonly minuteOptions: readonly number[] = [10, 15, 20, 30];

  protected readonly selectedLevel = signal<CefrLevel>('A2');
  protected readonly selectedMinutes = signal<number>(15);
  protected readonly focusGoal = signal('');

  protected readonly overview = signal<StudyPlansOverviewDto>({ activePlan: null, draftPlan: null });
  protected readonly viewingTab = signal<'active' | 'draft'>('active');

  protected readonly loading = signal(false);
  protected readonly generating = signal(false);
  protected readonly accepting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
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

  ngOnInit(): void {
    void this.loadCurrent();
  }

  protected onFocusGoalInput(event: Event): void {
    this.focusGoal.set((event.target as HTMLInputElement).value);
  }

  protected async onGenerate(): Promise<void> {
    if (this.generating()) return;
    this.generating.set(true);
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.infoBanner.set(null);

    try {
      const ov = await firstValueFrom(
        this.aiApi.generateStudyPlan({
          targetLanguage: 'es',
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
    this.errorMessage.set(null);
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

  private async loadCurrent(): Promise<void> {
    this.loading.set(true);
    try {
      const ov = await firstValueFrom(this.aiApi.getCurrentStudyPlan('es'));
      this.overview.set(ov);
      this.viewingTab.set(ov.activePlan ? 'active' : 'draft');
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.loading.set(false);
    }
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.errorMessage.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }
}
