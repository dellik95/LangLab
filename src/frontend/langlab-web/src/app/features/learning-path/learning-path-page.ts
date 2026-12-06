import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { LearningPathModuleDto } from '../../core/vocabulary/vocabulary.models';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiLink,
  UiPageHeader,
  UiProgressBar,
  UiProgressRing,
  UiStateBox,
} from '../../shared/ui';
import { LearningPathModuleCard } from './components/learning-path-module-card';

@Component({
  selector: 'll-learning-path-page',
  imports: [
    LearningPathModuleCard,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiLink,
    UiPageHeader,
    UiProgressBar,
    UiProgressRing,
    UiStateBox,
  ],
  templateUrl: './learning-path-page.html',
})
export class LearningPathPage {
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly sessionStore = inject(SessionStore);

  protected readonly selectedCourseSlug = signal<string | null>(null);
  protected readonly expandedModuleIds = signal<ReadonlySet<string>>(new Set());
  protected readonly enrolling = signal(false);
  protected readonly enrolledNotice = signal(false);
  protected readonly refreshTick = signal(0);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly pathResource = resource({
    params: () => ({
      language: this.activeLanguage(),
      courseSlug: this.selectedCourseSlug(),
      tick: this.refreshTick(),
    }),
    loader: ({ params }) =>
      firstValueFrom(this.vocabApi.getLearningPath(params.language, params.courseSlug)),
  });

  protected readonly path = computed(() => this.pathResource.value() ?? null);

  protected selectCourse(slug: string | null): void {
    if (!slug) return;
    this.enrolledNotice.set(false);
    this.selectedCourseSlug.set(slug);
    this.expandedModuleIds.set(new Set());
  }

  protected isModuleExpanded(mod: LearningPathModuleDto): boolean {
    const manual = this.expandedModuleIds();
    if (manual.size === 0) {
      return mod.status === 'Active';
    }
    return manual.has(mod.moduleId);
  }

  protected toggleModule(moduleId: string): void {
    const current = new Set(this.expandedModuleIds());
    if (current.size === 0) {
      const activeMod = this.path()?.modules.find((m) => m.status === 'Active');
      if (activeMod && activeMod.moduleId !== moduleId) {
        current.add(activeMod.moduleId);
      }
    }

    if (current.has(moduleId)) {
      current.delete(moduleId);
    } else {
      current.add(moduleId);
    }
    this.expandedModuleIds.set(current);
  }

  protected async onEnroll(courseId: string): Promise<void> {
    if (this.enrolling()) return;
    this.enrolling.set(true);
    try {
      await firstValueFrom(this.vocabApi.enrollInCourse(courseId));
      this.enrolledNotice.set(true);
      this.refreshTick.update((t) => t + 1);
    } finally {
      this.enrolling.set(false);
    }
  }
}
