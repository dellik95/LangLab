import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, linkedSignal } from '@angular/core';
import { ApiErrorKind, isApiError, normalizeHttpError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';

export function aiFailure(error: unknown) {
  const issue = normalizeHttpError(error);
  const code = issue.code?.toLowerCase() ?? '';
  const name = error instanceof Error || error instanceof DOMException ? error.name : '';
  const key = name === 'AbortError' || code.includes('cancel') ? 'ai.requestCancelled'
    : name === 'TimeoutError' || code.includes('timeout') || [408, 504].includes(issue.status) ? 'ai.requestTimeout'
    : code === 'ai.speech_unavailable' ? 'ai.speakingUnavailable'
    : code === 'ai.speech_audio_invalid_format' ? 'ai.speakingInvalidAudio'
    : issue.kind === ApiErrorKind.RateLimited || code.includes('quota') ? 'ai.quotaReached'
    : 'common.errorGeneric';
  const detail = isApiError(error) || error instanceof HttpErrorResponse ? issue.detail.trim() : '';
  return { key, detail, traceId: issue.traceId };
}

export function aiErrors(scope: () => unknown, readError: () => unknown = () => null) {
  const i18n = inject(I18nStore);
  const command = linkedSignal({ source: scope, computation: (): ReturnType<typeof aiFailure> | null => null });
  const issue = computed(() => {
    const err = readError();
    return command() ?? (err ? aiFailure(err) : null);
  });
  const message = computed(() => {
    const problem = issue();
    if (!problem) return null;
    const label = i18n.translate(problem.key);
    if (!problem.detail) return label;
    return problem.key === 'common.errorGeneric' ? problem.detail : label + ' ' + problem.detail;
  });
  return {
    message, traceId: computed(() => issue()?.traceId ?? null),
    clear: () => command.set(null),
    show: (error: unknown) => command.set(aiFailure(error)),
    validation: (key: string) => command.set({ key, detail: '', traceId: null }),
  };
}
