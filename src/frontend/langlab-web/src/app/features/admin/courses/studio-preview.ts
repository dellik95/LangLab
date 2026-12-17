import { BlueprintLessonDto, BlueprintModuleDto } from './course-studio-api.service';
import { Component, computed, inject, signal, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { parseHandbookJson } from '../../../shared/ui/lesson-handbook/handbook.models';
import { UiBadge, UiButton, UiCard, UiIcon, UiInput } from '../../../shared/ui';
import { UiLessonHandbook } from '../../../shared/ui/lesson-handbook/ui-lesson-handbook';
import { LessonBlockEditorComponent } from './lesson-block-editor/lesson-block-editor';
import { StudioGeneration } from './studio-generation';

@Component({
  selector: 'll-studio-preview',
  imports: [
    UiCard,
    UiBadge,
    UiInput,
    UiIcon,
    UiButton,
    UiLessonHandbook,
    LessonBlockEditorComponent,
    TranslatePipe,
  ],
  templateUrl: './studio-preview.html',
})
export class StudioPreview {
  protected readonly generation = inject(StudioGeneration);
  protected readonly blueprint = this.generation.blueprint;
  readonly retry = output<{ module: number; lesson: number }>();
  protected readonly selectedModuleIdx = signal(0);
  protected readonly selectedLessonIdx = signal(0);
  protected readonly lessonPaneMode = signal<'preview' | 'edit'>('preview');

  protected readonly activeModule = computed<BlueprintModuleDto | null>(
    () => this.blueprint()?.modules[this.selectedModuleIdx()] ?? null,
  );
  protected readonly activeLesson = computed<BlueprintLessonDto | null>(
    () => this.activeModule()?.lessons[this.selectedLessonIdx()] ?? null,
  );
  protected readonly activeHandbook = computed(() =>
    parseHandbookJson(this.activeLesson()?.contentJson ?? null),
  );

  protected selectLesson(mIdx: number, lIdx: number): void {
    this.selectedModuleIdx.set(mIdx);
    this.selectedLessonIdx.set(lIdx);
  }

  protected updateModuleTitle(mIdx: number, value: string): void {
    this.blueprint.update((bp) => {
      if (!bp) return null;
      const modules = bp.modules.map((m, idx) => (idx === mIdx ? { ...m, title: value } : m));
      return { ...bp, modules };
    });
  }

  protected updateActiveLessonField(
    field: 'title' | 'summary' | 'contentJson',
    value: string,
  ): void {
    const mIdx = this.selectedModuleIdx();
    const lIdx = this.selectedLessonIdx();
    this.blueprint.update((bp) => {
      if (!bp) return null;
      const modules = bp.modules.map((m, mi) => {
        if (mi !== mIdx) return m;
        return {
          ...m,
          lessons: m.lessons.map((l, li) => (li === lIdx ? { ...l, [field]: value } : l)),
        };
      });
      return { ...bp, modules };
    });
  }
}
