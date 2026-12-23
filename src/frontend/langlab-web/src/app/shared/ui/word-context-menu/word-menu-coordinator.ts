import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, inject, linkedSignal, resource } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { ENTITLEMENT_KEYS, SessionStore } from '../../../core/session/session.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { WordContextMenuService } from './word-context-menu.service';

const COPY_NOTICE_MS = 450;
const EXAMPLE_LIMIT = 220;

export class WordMenuCoordinator {
  private readonly menu = inject(WordContextMenuService);
  private readonly lookup = inject(WordLookupService);
  private readonly vocabulary = inject(VocabularyApiService);
  private readonly session = inject(SessionStore);
  private readonly i18n = inject(I18nStore);
  private readonly speech = inject(SpeechService);
  private readonly document = inject(DOCUMENT);
  private readonly destroy = inject(DestroyRef);
  private copyTimer?: ReturnType<typeof setTimeout>;

  // Resource drops stale lookups. Commands also check the identity of this exact selection and session.
  private readonly request = computed(() => {
    const selection = this.menu.state();
    return selection && this.session.isAuthenticated()
      ? { selection, locale: this.i18n.locale(), generation: this.session.sessionGeneration() }
      : undefined;
  });
  private readonly translateRequested = linkedSignal({ source: this.request, computation: () => false });
  private readonly contextual = linkedSignal({ source: this.request, computation: () => false });
  private readonly result = resource({
    params: () => {
      const current = this.request();
      return current && this.translateRequested() ? { ...current, contextual: this.contextual() } : undefined;
    },
    loader: ({ params: { selection, contextual } }) =>
      this.lookup.lookup(selection.word, selection.targetLanguage, selection.contextSentence,
        selection.lessonId, selection.lessonVersion, contextual),
  });
  private readonly draft = linkedSignal({
    source: this.request, computation: () => ({ saving: false, saved: false, error: false, manual: false }),
  });
  readonly translation = linkedSignal({ source: this.request, computation: () => '' });
  private readonly copied = linkedSignal({ source: this.menu.state, computation: () => false });
  readonly view = computed(() => {
    const menu = this.menu.state();
    const lookupResult = this.result.hasValue() ? this.result.value() : null;
    const from = menu?.targetLanguage.split('-')[0];
    const locale = this.i18n.locale();
    const draft = this.draft();
    const translation = lookupResult?.translation.trim();
    const hasRealTranslation = !!translation && !(lookupResult?.source === 'Fallback'
      && translation.toLowerCase() === lookupResult.lemma.trim().toLowerCase());
    return {
      menu, lookupResult, hasRealTranslation, lookingUp: this.result.isLoading(),
      translated: this.translateRequested(),
      canTranslate: !!this.request() && !this.translateRequested() && !draft.manual,
      contextual: this.contextual(),
      lookupFailed: !!this.result.error(),
      canUseContext: !!menu && this.translateRequested() && !this.result.isLoading() && !draft.manual && !draft.saving &&
        !!menu.contextSentence.trim() && menu.contextSentence.trim() !== menu.word.trim() &&
        lookupResult?.source !== 'Lesson' && this.session.hasEntitlement(ENTITLEMENT_KEYS.aiTranslator),
      saving: draft.saving, saveError: draft.error, manualMode: draft.manual, manualTranslation: this.translation(),
      isAlreadySaved: draft.saved || !!lookupResult?.savedUserWordId,
      authenticated: !!this.request(), speechSupported: this.speech.supported(), copied: this.copied(),
      isSpeakingCurrent: !!menu && this.speech.isSpeakingText(lookupResult?.lemma || menu.word),
      translatorParams: { text: menu?.word, from, to: from === locale ? 'es' : locale },
    };
  });

  constructor() {
    this.destroy.onDestroy(() => clearTimeout(this.copyTimer));
  }

  translate(): void {
    if (this.request()) this.translateRequested.set(true);
  }

  toggleContext(): void {
    if (this.view().canUseContext) {
      this.translateRequested.set(true);
      this.contextual.update(value => !value);
    }
  }

  async add(): Promise<void> {
    const { menu, lookupResult, lookingUp, hasRealTranslation } = this.view();
    if (!menu || !this.request() || lookingUp) return;
    if (!lookupResult || !hasRealTranslation) {
      this.draft.update(value => ({ ...value, manual: true }));
      return;
    }
    await this.persist(() => this.lookup.saveToDictionary(lookupResult, menu.contextSentence));
  }

  cancelManual(): void {
    this.draft.update(value => ({ ...value, manual: false, error: false }));
  }

  async saveManual(): Promise<void> {
    const current = this.request()?.selection;
    const translation = this.translation().trim();
    if (!current || !translation || !this.draft().manual) return;
    const different = current.contextSentence.trim().toLowerCase() !== current.word.trim().toLowerCase();
    await this.persist(() => firstValueFrom(this.vocabulary.saveWord({
      targetLanguage: current.targetLanguage, lemma: current.word, translation,
      example: different ? current.contextSentence.slice(0, EXAMPLE_LIMIT) : '',
      topic: '', partOfSpeech: '', sourceType: current.lessonId ? 'Lesson' : 'Manual', sourceId: current.lessonId,
    })));
  }

  private async persist(save: () => Promise<unknown>): Promise<void> {
    const requestId = this.request();
    if (!requestId || this.draft().saving || this.view().isAlreadySaved) return;
    this.draft.update(value => ({ ...value, saving: true, error: false }));
    try {
      await save();
      if (!this.destroy.destroyed && requestId === this.request()) {
        this.draft.set({ saving: false, saved: true, error: false, manual: false });
      }
    } catch {
      if (!this.destroy.destroyed && requestId === this.request()) {
        this.draft.update(value => ({ ...value, saving: false, error: true }));
      }
    }
  }

  speak(): void {
    const { menu, lookupResult } = this.view();
    if (menu) void this.speech.speak(lookupResult?.lemma || menu.word, menu.targetLanguage);
  }

  async copy(): Promise<void> {
    const { menu, lookupResult } = this.view();
    const clipboard = this.document.defaultView?.navigator.clipboard;
    if (!menu || !clipboard) return;
    try {
      await clipboard.writeText(lookupResult?.lemma || menu.word);
    } catch {
      return;
    }
    if (this.destroy.destroyed || this.menu.state() !== menu) return;
    this.copied.set(true);
    clearTimeout(this.copyTimer);
    this.copyTimer = setTimeout(() => {
      if (this.menu.state() === menu) this.close();
    }, COPY_NOTICE_MS);
  }

  close(): void {
    clearTimeout(this.copyTimer);
    this.menu.close();
  }
}

export type WordMenuView = ReturnType<WordMenuCoordinator['view']>;
