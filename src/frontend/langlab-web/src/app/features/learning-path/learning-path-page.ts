import { rxResource } from '@angular/core/rxjs-interop';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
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

  private readonly scope = computed(() => this.sessionStore.learningContext());
  protected readonly selectedCourseSlug = linkedSignal({ source: this.scope, computation: (): string | null => null });
  protected readonly enrollmentError = linkedSignal({ source: this.selectedCourseSlug, computation: () => false });
  protected readonly enrolling = signal(false);
  protected readonly enrolledNotice = linkedSignal({ source: this.scope, computation: () => false });
  protected readonly refreshTick = signal(0);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly pathResource = rxResource({
    params: () => ({
      language: this.activeLanguage(), session: this.sessionStore.sessionGeneration(),
      courseSlug: this.selectedCourseSlug(),
      tick: this.refreshTick(),
    }),
    stream: ({ params }) => this.vocabApi.getLearningPath(params.language, params.courseSlug),
  });

  protected readonly path = computed(() => this.pathResource.hasValue() ? this.pathResource.value() : null);
  private readonly expanded = linkedSignal({
    source: this.path,
    computation: path => new Set(path?.modules.filter(mod => mod.status === 'Active').map(mod => mod.moduleId)),
  });

  protected selectCourse(slug: string | null): void {
    if (!slug || !this.path()?.levels.some(level => level.courseSlug === slug)) return;
    this.enrolledNotice.set(false);
    this.selectedCourseSlug.set(slug);
  }

  protected isModuleExpanded(mod: LearningPathModuleDto): boolean {
    return this.expanded().has(mod.moduleId);
  }

  protected toggleModule(id: string): void {
    if (!this.path()?.modules.some(mod => mod.moduleId === id)) return;
    const next = new Set(this.expanded());
    if (next.has(id)) next.delete(id);
    else next.add(id);
    this.expanded.set(next);
  }

  protected async onEnroll(courseId: string): Promise<void> {
    if (this.enrolling() || courseId !== this.path()?.activeCourseId) return;
    const path = this.path();
    this.enrollmentError.set(false);
    this.enrolling.set(true);
    try {
      await firstValueFrom(this.vocabApi.enrollInCourse(courseId));
      if (path !== this.path()) return;
      this.enrolledNotice.set(true);
      this.refreshTick.update((t) => t + 1);
    } catch {
      if (path === this.path()) this.enrollmentError.set(true);
    } finally {
      this.enrolling.set(false);
    }
  }
}
