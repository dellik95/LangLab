import { computed, inject, resource, signal, type Signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { PublishedLessonsApiService } from '../../core/content/published-lessons-api.service';
import { I18nStore } from '../../core/i18n/i18n.store';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import type { LessonLexemeItemDto } from '../../core/vocabulary/vocabulary.models';
import { canQueue, LessonProgressWriter } from './lesson-progress-writer';

export function lessonData(lessonId: Signal<string>) {
  const api = inject(PublishedLessonsApiService);
  const i18n = inject(I18nStore);
  const offline = inject(OfflineStorageService);
  const session = inject(SessionStore);
  const writer = inject(LessonProgressWriter);
  const vocabulary = inject(VocabularyApiService);
  const owner = computed(() => ({
    userId: session.user()?.id ?? '', session: session.sessionGeneration(), lessonId: lessonId(),
  }));
  const lesson = resource({
    params: () => ({ owner: owner(), locale: i18n.locale(), online: offline.isOnline() && !session.isOfflineSession() }),
    loader: async ({ params, abortSignal }) => {
      const { lessonId: id, userId } = params.owner;
      void import('../../shared/ui/lesson-handbook/ui-lesson-handbook').catch(() => undefined);
      await writer.settle(params.owner);
      abortSignal.throwIfAborted();
      const cached = async () => session.hasOfflineAccess() ? offline.findLessonAsPublishedDto(userId, id) : null;
      const load = async () => {
        if (!params.online) {
          const item = await cached();
          if (item) return { item, cached: true };
        }
        try {
          return { item: await firstValueFrom(api.getLesson(id)), cached: false };
        } catch (error) {
          const item = canQueue(error) && await cached();
          if (!item) throw error;
          return { item, cached: true };
        }
      };
      const result = await load();
      abortSignal.throwIfAborted();
      const queued = session.hasOfflineAccess() && offline.pendingSyncCount()
        ? (await offline.listPendingActions(userId)).filter(row => row.lessonId === id && row.kind === 'lesson_progress').at(-1)
        : undefined;
      abortSignal.throwIfAborted();
      const { lessonVersion } = result.item;
      const pending = queued?.expectedLessonVersion === undefined || queued.expectedLessonVersion === lessonVersion
        ? queued : undefined;
      const progress = pending ? {
        lessonId: id, lastSectionId: pending.lastSectionId, stateJson: pending.stateJson ?? '{}',
        isCompleted: pending.isCompleted, progressPercent: pending.progressPercent,
        trainerGeneration: pending.resetTrainer ? pending.clientEventId : pending.expectedGeneration,
        completedAtUtc: pending.isCompleted ? pending.occurredAtUtc : null, updatedAtUtc: pending.occurredAtUtc,
      } : result.item.progress;
      const attempt = writer.open({ ...params.owner, lessonVersion }, progress, !!pending);
      return { cached: result.cached, attempt, item: { ...result.item, progress: attempt.restore(progress) } };
    },
  });
  const revision = computed(() => {
    const language = lesson.hasValue() ? lesson.value().item.targetLanguage : session.user()?.activeTargetLanguage;
    return vocabulary.revision(language ?? '');
  });
  const lexemes = rxResource({
    params: () => offline.isOnline() && !session.isOfflineSession() && lessonId()
      ? { ...owner(), locale: i18n.locale(), revision: revision() } : undefined,
    stream: ({ params }) => vocabulary.getLessonVocabulary(params.lessonId),
  });
  const saving = signal<string | null>(null);
  const saveFailed = signal(false);
  async function save(lex: LessonLexemeItemDto) {
    if (lex.savedUserWordId || saving()) return;
    const target = owner();
    saving.set(lex.lexemeId);
    saveFailed.set(false);
    try {
      await firstValueFrom(vocabulary.saveWord({
        lexemeId: lex.lexemeId, example: lex.contextExample, sourceType: 'Lesson', sourceId: target.lessonId,
      }));
    } catch {
      if (target === owner()) saveFailed.set(true);
    } finally {
      saving.set(null);
    }
  }
  return { lesson, lexemes, saving, save, saveFailed };
}
