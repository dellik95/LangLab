import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom, Subject, takeUntil, type Observable } from 'rxjs';
import {
  CourseStudioApiService,
  type CourseBlueprintResponseDto,
  type GenerateCourseBlueprintRequestDto,
} from './course-studio-api.service';

export interface LessonIndex {
  module: number;
  lesson: number;
}

@Injectable()
export class StudioGeneration {
  private readonly api = inject(CourseStudioApiService);
  private readonly destroy = inject(DestroyRef);
  private readonly stop = new Subject<void>();
  private source?: GenerateCourseBlueprintRequestDto;
  readonly blueprint = signal<CourseBlueprintResponseDto | null>(null);
  readonly busy = signal(false);
  readonly current = signal<LessonIndex | null>(null);
  readonly cancelled = signal(false);
  private readonly failures = signal<readonly LessonIndex[]>([]);

  failed(module: number, lesson: number) {
    return this.failures().some((row) => row.module === module && row.lesson === lesson);
  }

  cancel() {
    if (!this.busy()) return;
    this.cancelled.set(true);
    this.stop.next();
  }

  private read<T>(request: Observable<T>) {
    return firstValueFrom(request.pipe(takeUntil(this.stop), takeUntilDestroyed(this.destroy)), {
      defaultValue: null,
    });
  }

  async run(source?: GenerateCourseBlueprintRequestDto, only?: LessonIndex) {
    if (this.busy()) return;
    this.busy.set(true);
    this.cancelled.set(false);
    try {
      if (source) {
        this.source = source;
        this.failures.set([]);
        const result = await this.read(this.api.generateCourseBlueprint(source));
        if (this.destroy.destroyed || this.cancelled()) return;
        if (!result) throw new Error('Empty course outline');
        this.blueprint.set(result);
      }
      const plan = this.blueprint();
      if (!plan || !this.source) return;
      let firstError: unknown;
      for (const [mi, module] of plan.modules.entries()) {
        for (const [li, lesson] of module.lessons.entries()) {
          if (this.destroy.destroyed || this.cancelled()) return;
          if (lesson.contentJson || (only && (mi !== only.module || li !== only.lesson))) continue;
          const index = { module: mi, lesson: li };
          this.current.set(index);
          this.failures.update((rows) =>
            rows.filter((row) => row.module !== mi || row.lesson !== li),
          );
          try {
            const result = await this.read(
              this.api.generateLessonBlocks({
                topicOrTitle: lesson.title,
                sourceText: this.source.sourceText,
                moduleTitle: module.title,
                lessonFocus: [module.summary, lesson.summary, this.source.additionalInstructions]
                  .filter(Boolean)
                  .join('\n'),
                levelCode: plan.levelCode,
                targetLanguage: plan.targetLanguage,
                instructionLocale: plan.instructionLocale,
                targetAudience: plan.targetAudience,
                pedagogicalStyle: plan.pedagogicalStyle,
                existingHandbookJson: null,
              }),
            );
            if (this.destroy.destroyed || this.cancelled()) return;
            if (!result?.contentJson?.trim()) throw new Error('Empty lesson');
            this.blueprint.update(
              (bp) =>
                bp && {
                  ...bp,
                  providerName: result.providerName,
                  modelName: result.modelName,
                  modules: bp.modules.map((m, i) =>
                    i !== mi
                      ? m
                      : {
                          ...m,
                          lessons: m.lessons.map((l, j) =>
                            j !== li || l.contentJson
                              ? l
                              : {
                                  ...l,
                                  summary:
                                    l.summary === lesson.summary ? result.summary : l.summary,
                                  contentJson: result.contentJson,
                                  theoryText: result.theoryText,
                                  examplesText: result.examplesText,
                                },
                          ),
                        },
                  ),
                },
            );
          } catch (error) {
            firstError ??= error;
            this.failures.update((rows) => [...rows, index]);
          }
        }
      }
      if (firstError) throw firstError;
    } finally {
      this.busy.set(false);
      this.current.set(null);
    }
  }
}
