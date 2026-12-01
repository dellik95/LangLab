import { Component, computed, DestroyRef, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom, map } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  LessonProgressChangeEvent,
  LessonReader,
  parseHandbookJson,
  UiCard,
  UiLessonHandbook,
  UiLink,
  UiStateBox,
} from '../../shared/ui';
import { CatalogApiService } from '../catalog/catalog-api.service';

const PROGRESS_DEBOUNCE_MS = 350;

@Component({
  selector: 'll-lesson-player-page',
  imports: [LessonReader, RouterLink, TranslatePipe, UiCard, UiLessonHandbook, UiLink, UiStateBox],
  templateUrl: './lesson-player-page.html',
})
export class LessonPlayerPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(CatalogApiService);
  private readonly destroyRef = inject(DestroyRef);

  private saveTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly lessonId = toSignal(
    this.route.paramMap.pipe(map((params) => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  protected readonly lessonResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.api.getLesson(params)),
  });

  protected readonly lesson = computed(() => this.lessonResource.value() ?? null);
  protected readonly handbook = computed(() => parseHandbookJson(this.lesson()?.contentJson));
  protected readonly savingProgress = signal(false);
  protected readonly localCompletedIds = signal<ReadonlySet<string>>(new Set());

  protected readonly completedLessonIds = computed(() => {
    const serverIds = this.lesson()?.completedLessonIds ?? [];
    const merged = new Set<string>(serverIds);
    for (const id of this.localCompletedIds()) {
      merged.add(id);
    }
    return merged;
  });

  protected readonly totalSyllabusLessons = computed(() =>
    (this.lesson()?.syllabus ?? []).reduce((sum, m) => sum + m.lessons.length, 0),
  );

  protected readonly courseProgressPercent = computed(() => {
    const total = this.totalSyllabusLessons();
    if (total === 0) return 0;
    return Math.min(100, Math.round((this.completedLessonIds().size / total) * 100));
  });

  constructor() {
    this.destroyRef.onDestroy(() => {
      if (this.saveTimer !== null) {
        clearTimeout(this.saveTimer);
      }
    });
  }

  protected isLessonCompleted(id: string): boolean {
    return this.completedLessonIds().has(id);
  }

  protected onProgressChange(event: LessonProgressChangeEvent): void {
    const currentLessonId = this.lessonId();
    if (!currentLessonId) return;

    if (event.isCompleted) {
      this.localCompletedIds.update((set) => new Set([...set, currentLessonId]));
    }

    if (this.saveTimer !== null) {
      clearTimeout(this.saveTimer);
      this.saveTimer = null;
    }

    const persist = () => {
      this.savingProgress.set(true);
      void firstValueFrom(
        this.api.saveLessonProgress(currentLessonId, {
          progressPercent: event.progressPercent,
          isCompleted: event.isCompleted,
          stateJson: event.stateJson,
        }),
      )
        .catch(() => {
          // Keep local interactive state usable even on transient network hiccups
        })
        .finally(() => {
          this.savingProgress.set(false);
        });
    };

    if (event.isCompleted) {
      persist();
    } else {
      this.saveTimer = setTimeout(persist, PROGRESS_DEBOUNCE_MS);
    }
  }
}
