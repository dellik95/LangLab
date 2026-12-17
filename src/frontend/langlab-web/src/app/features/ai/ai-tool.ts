import { computed, DestroyRef, inject, linkedSignal, type Signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import type { Observable } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { SessionStore } from '../../core/session/session.store';

// Each page owns its request generation. Session changes also invalidate identical language codes.
export function aiContext(language: Signal<string>) {
  const session = inject(SessionStore);
  const i18n = inject(I18nStore);
  const destroy = inject(DestroyRef);
  const key = computed(() => ({
    language: language(), locale: i18n.locale(), session: session.sessionGeneration(),
  }));
  let generation = 0;
  function capture() {
    const owner = key();
    return () => !destroy.destroyed && owner === key();
  }
  function begin() {
    const valid = capture();
    const ticket = ++generation;
    return () => valid() && generation === ticket;
  }
  function local<T>(initial: T) {
    return linkedSignal({ source: key, computation: (): T => initial });
  }
  return { key, capture, begin, local, cancel: () => ++generation };
}

export function aiHistory<T extends { readonly targetLanguage: string }>(
  context: ReturnType<typeof aiContext>, load: () => Observable<readonly T[]>,
) {
  const source = rxResource({
    params: () => context.key().language ? context.key() : undefined,
    stream: load,
  });
  const items = computed(() => source.hasValue()
    ? source.value().filter(item => item.targetLanguage === context.key().language) : []);
  return { items, loading: source.isLoading, error: source.error, reload: () => source.reload() };
}
