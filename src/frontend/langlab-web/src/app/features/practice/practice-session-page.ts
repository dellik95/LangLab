import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../core/practice/practice-api.service';
import {
  ExerciseSessionDto,
  ExerciseSessionItemDto,
  GradeResultDto,
} from '../../core/practice/practice.models';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { CharPaletteInput } from '../../shared/ui/char-palette-input/char-palette-input';
import { UiAlert, UiBadge, UiButton, UiCard, UiHint, UiLink, UiStateBox } from '../../shared/ui';
import { UiSpeakButton } from '../../shared/ui/speak-button/ui-speak-button';
import { PracticeExerciseSetSidebar } from './components/practice-exercise-set-sidebar';
import { PracticeFeedbackBanner } from './components/practice-feedback-banner';
import { PracticeDictationRenderer } from './renderers/practice-dictation-renderer';
import {
  OpenAiAnswerDraft,
  PracticeOpenAiRenderer,
} from './renderers/practice-open-ai-renderer';

@Component({
  selector: 'll-practice-session-page',
  imports: [
    CharPaletteInput,
    PracticeDictationRenderer,
    PracticeExerciseSetSidebar,
    PracticeFeedbackBanner,
    PracticeOpenAiRenderer,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiHint,
    UiLink,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './practice-session-page.html',
  host: {
    '(window:keydown)': 'onGlobalKeyDown($event)',
  },
})
export class PracticeSessionPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly practiceApi = inject(PracticeApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly sessionStore = inject(SessionStore);

  protected readonly loading = signal(true);
  protected readonly submitting = signal(false);
  protected readonly completing = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly focusMode = signal(false);

  protected readonly session = signal<ExerciseSessionDto | null>(null);
  protected readonly currentIndex = signal(0);

  // Per-item interactive answer state
  protected readonly selectedChoiceIndex = signal<number | null>(null);
  protected readonly selectedBool = signal<boolean | null>(null);
  protected readonly fillAnswers = signal<string[]>(['']);
  protected readonly translationText = signal('');
  protected readonly orderedTokens = signal<string[]>([]);
  protected readonly remainingTokens = signal<string[]>([]);
  protected readonly selectedLeftItem = signal<string | null>(null);
  protected readonly matchedPairs = signal<Record<string, string>>({});
  protected readonly conjugationAnswers = signal<string[]>([]);
  protected readonly dictationText = signal('');
  protected readonly readingAnswers = signal<number[]>([]);
  protected readonly errorCorrectionText = signal('');
  protected readonly openAiDraft = signal<OpenAiAnswerDraft>({
    text: '',
    audioBase64: null,
    audioContentType: null,
    consentGranted: false,
  });

  protected readonly hintRevealed = signal(false);
  protected readonly currentFeedback = signal<GradeResultDto | null>(null);
  private currentRequestId = '';

  protected readonly currentItem = computed<ExerciseSessionItemDto | null>(() => {
    const s = this.session();
    if (!s || s.items.length === 0) return null;
    const idx = Math.max(0, Math.min(this.currentIndex(), s.items.length - 1));
    return s.items[idx];
  });

  protected readonly progressPercent = computed(() => {
    const s = this.session();
    if (!s || s.totalItems === 0) return 0;
    return Math.round((s.answeredItems / s.totalItems) * 100);
  });

  protected readonly allAnswered = computed(() => {
    const s = this.session();
    return Boolean(s && s.answeredItems >= s.totalItems);
  });

  protected readonly promptOptions = computed<readonly string[]>(() => {
    const payload = this.currentItem()?.prompt.payload;
    const opts = payload?.['options'];
    return Array.isArray(opts) ? opts.map(String) : [];
  });

  protected readonly fillSentence = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['sentence'] === 'string' ? payload['sentence'] : '';
  });

  protected readonly trueFalseStatement = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['statement'] === 'string' ? payload['statement'] : '';
  });

  protected readonly translationSource = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['sourceText'] === 'string' ? payload['sourceText'] : '';
  });

  protected readonly matchingLeftItems = computed<readonly string[]>(() => {
    const payload = this.currentItem()?.prompt.payload;
    const items = payload?.['leftItems'];
    return Array.isArray(items) ? items.map(String) : [];
  });

  protected readonly matchingRightItems = computed<readonly string[]>(() => {
    const payload = this.currentItem()?.prompt.payload;
    const items = payload?.['rightItems'];
    return Array.isArray(items) ? items.map(String) : [];
  });

  protected readonly conjugationVerb = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['verb'] === 'string' ? payload['verb'] : '';
  });

  protected readonly conjugationTense = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['tense'] === 'string' ? payload['tense'] : '';
  });

  protected readonly conjugationPronouns = computed<readonly string[]>(() => {
    const payload = this.currentItem()?.prompt.payload;
    const items = payload?.['pronouns'];
    return Array.isArray(items) ? items.map(String) : [];
  });

  protected readonly readingPassage = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['passage'] === 'string' ? payload['passage'] : '';
  });

  protected readonly readingQuestions = computed<
    readonly { readonly question: string; readonly options: readonly string[] }[]
  >(() => {
    const payload = this.currentItem()?.prompt.payload;
    const qs = payload?.['questions'];
    if (!Array.isArray(qs)) return [];
    return qs.map((q) => {
      const obj = q as Record<string, unknown>;
      return {
        question: String(obj['question'] ?? ''),
        options: Array.isArray(obj['options']) ? obj['options'].map(String) : [],
      };
    });
  });

  protected readonly incorrectSentence = computed<string>(() => {
    const payload = this.currentItem()?.prompt.payload;
    return typeof payload?.['incorrectSentence'] === 'string'
      ? payload['incorrectSentence']
      : '';
  });

  protected readonly canSubmit = computed(() => {
    const item = this.currentItem();
    const fb = this.currentFeedback();
    const blockedByFeedback = fb !== null && fb.gradeStatus !== 'ProviderUnavailable';
    if (!item || blockedByFeedback || this.submitting()) {
      return false;
    }

    switch (item.prompt.type) {
      case 'MultipleChoice':
        return this.selectedChoiceIndex() !== null;
      case 'TrueFalse':
        return this.selectedBool() !== null;
      case 'FillInBlank':
        return this.fillAnswers().some((a) => a.trim().length > 0);
      case 'Translation':
        return this.translationText().trim().length > 0;
      case 'WordOrder':
        return this.orderedTokens().length > 0;
      case 'Matching':
        return Object.keys(this.matchedPairs()).length === this.matchingLeftItems().length;
      case 'Conjugation':
        return this.conjugationAnswers().some((a) => a.trim().length > 0);
      case 'Dictation':
        return this.dictationText().trim().length > 0;
      case 'ReadingComprehension':
        return (
          this.readingQuestions().length > 0 &&
          this.readingAnswers().every((idx) => idx >= 0)
        );
      case 'ErrorCorrection':
        return this.errorCorrectionText().trim().length > 0;
      case 'FreeWriting':
      case 'RoleplayPrompt':
        return this.openAiDraft().text.trim().length >= 3;
      case 'SpokenResponse':
        return (
          Boolean(this.openAiDraft().audioBase64) ||
          this.openAiDraft().text.trim().length > 0
        );
      default:
        return false;
    }
  });

  protected readonly speakableSpanishText = computed<string | null>(() => {
    const item = this.currentItem();
    if (!item) return null;
    switch (item.prompt.type) {
      case 'FillInBlank':
        return this.fillSentence().replace(/___/g, '...');
      case 'Translation':
        return item.prompt.direction === 'TargetToInstruction' ? this.translationSource() : null;
      default:
        return null;
    }
  });

  async ngOnInit(): Promise<void> {
    const sessionId = this.route.snapshot.paramMap.get('id');
    if (!sessionId) {
      await this.router.navigate(['/app/practice']);
      return;
    }

    try {
      const loaded = await firstValueFrom(this.practiceApi.getSession(sessionId));
      if (loaded.status === 'Completed') {
        await this.router.navigate(['/app/practice/results', loaded.sessionId], { replaceUrl: true });
        return;
      }

      this.session.set(loaded);
      this.selectItemIndex(loaded.currentItemIndex);
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.loading.set(false);
    }
  }

  protected selectItemIndex(index: number): void {
    const s = this.session();
    if (!s || index < 0 || index >= s.items.length) {
      return;
    }

    this.currentIndex.set(index);
    const item = s.items[index];
    this.hintRevealed.set(item.usedHint);
    this.currentFeedback.set(item.lastFeedback);
    this.currentRequestId = `req-${item.sessionItemId}-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;

    // Reset interactive inputs for this exercise type
    this.selectedChoiceIndex.set(null);
    this.selectedBool.set(null);
    this.translationText.set('');
    this.selectedLeftItem.set(null);
    this.matchedPairs.set({});

    const blankCount = Number(item.prompt.payload['blankCount'] ?? 1);
    this.fillAnswers.set(Array.from({ length: Math.max(1, blankCount) }, () => ''));

    const tokens = Array.isArray(item.prompt.payload['tokens'])
      ? (item.prompt.payload['tokens'] as unknown[]).map(String)
      : [];
    this.orderedTokens.set([]);
    this.remainingTokens.set([...tokens]);

    const pronouns = Array.isArray(item.prompt.payload['pronouns'])
      ? (item.prompt.payload['pronouns'] as unknown[]).map(String)
      : [];
    this.conjugationAnswers.set(Array.from({ length: pronouns.length }, () => ''));
    this.dictationText.set('');
    const readQs = Array.isArray(item.prompt.payload['questions'])
      ? item.prompt.payload['questions'].length
      : 0;
    this.readingAnswers.set(Array.from({ length: readQs }, () => -1));
    this.errorCorrectionText.set('');

    // Restore saved draft if previous AI grading attempt failed (#121)
    let restoredText = '';
    let restoredConsent = false;
    if (item.draftAnswerJson) {
      try {
        const parsed = JSON.parse(item.draftAnswerJson) as Record<string, unknown>;
        if (typeof parsed['text'] === 'string') restoredText = parsed['text'];
        if (typeof parsed['transcript'] === 'string' && !restoredText) restoredText = parsed['transcript'];
        if (typeof parsed['consentGranted'] === 'boolean') restoredConsent = parsed['consentGranted'];
      } catch {
        // Ignore malformed draft
      }
    }
    this.openAiDraft.set({
      text: restoredText,
      audioBase64: null,
      audioContentType: null,
      consentGranted: restoredConsent,
    });
  }

  protected onConjugationChange(index: number, value: string): void {
    this.conjugationAnswers.update((arr) => arr.map((v, i) => (i === index ? value : v)));
  }

  protected onReadingAnswer(questionIndex: number, optionIndex: number): void {
    this.readingAnswers.update((arr) =>
      arr.map((v, i) => (i === questionIndex ? optionIndex : v)),
    );
  }

  protected async onSkipCurrentItem(): Promise<void> {
    const s = this.session();
    const item = this.currentItem();
    if (!s || !item || this.submitting()) return;

    this.submitting.set(true);
    try {
      const res = await firstValueFrom(
        this.practiceApi.skipItem(s.sessionId, item.sessionItemId, 'provider_unavailable_or_skipped'),
      );
      this.session.update((prev) => {
        if (!prev) return prev;
        const updatedItems = prev.items.map((it) =>
          it.sessionItemId === item.sessionItemId
            ? { ...it, isAnswered: true, isSkipped: true, gradeStatus: 'Skipped' }
            : it,
        );
        return { ...prev, answeredItems: res.answeredItems, items: updatedItems };
      });
      this.currentFeedback.set(null);
      await this.onNextOrFinish();
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.submitting.set(false);
    }
  }

  protected async onRetryAiGrading(): Promise<void> {
    const item = this.currentItem();
    if (!item) return;
    this.currentRequestId = `req-${item.sessionItemId}-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
    this.currentFeedback.set(null);
    await this.onSubmit();
  }

  protected onFillChange(index: number, value: string): void {
    this.fillAnswers.update((arr) => arr.map((v, i) => (i === index ? value : v)));
  }

  protected pickWordToken(tokenIndex: number): void {
    if (this.currentFeedback()) return;
    const rem = [...this.remainingTokens()];
    const [picked] = rem.splice(tokenIndex, 1);
    if (picked !== undefined) {
      this.remainingTokens.set(rem);
      this.orderedTokens.update((list) => [...list, picked]);
    }
  }

  protected removeWordToken(orderedIndex: number): void {
    if (this.currentFeedback()) return;
    const ord = [...this.orderedTokens()];
    const [removed] = ord.splice(orderedIndex, 1);
    if (removed !== undefined) {
      this.orderedTokens.set(ord);
      this.remainingTokens.update((list) => [...list, removed]);
    }
  }

  protected moveWordToken(index: number, delta: -1 | 1): void {
    if (this.currentFeedback()) return;
    const target = index + delta;
    const ord = [...this.orderedTokens()];
    if (target < 0 || target >= ord.length) return;
    [ord[index], ord[target]] = [ord[target], ord[index]];
    this.orderedTokens.set(ord);
  }

  protected clearWordOrder(): void {
    if (this.currentFeedback()) return;
    const item = this.currentItem();
    const tokens = Array.isArray(item?.prompt.payload['tokens'])
      ? (item!.prompt.payload['tokens'] as unknown[]).map(String)
      : [];
    this.orderedTokens.set([]);
    this.remainingTokens.set([...tokens]);
  }

  protected selectLeft(left: string): void {
    if (this.currentFeedback()) return;
    this.selectedLeftItem.set(this.selectedLeftItem() === left ? null : left);
  }

  protected selectRight(right: string): void {
    if (this.currentFeedback()) return;
    const left = this.selectedLeftItem();
    if (!left) return;

    this.matchedPairs.update((pairs) => {
      const next = { ...pairs };
      // Ensure 1-to-1 pairing by removing any previous owner of `right`
      for (const [k, v] of Object.entries(next)) {
        if (v === right) {
          delete next[k];
        }
      }
      next[left] = right;
      return next;
    });
    this.selectedLeftItem.set(null);
  }

  protected unmatchLeft(left: string): void {
    if (this.currentFeedback()) return;
    this.matchedPairs.update((pairs) => {
      const next = { ...pairs };
      delete next[left];
      return next;
    });
  }

  protected isRightUsed(right: string): boolean {
    return Object.values(this.matchedPairs()).includes(right);
  }

  protected revealHint(): void {
    this.hintRevealed.set(true);
  }

  protected async onSubmit(): Promise<void> {
    const s = this.session();
    const item = this.currentItem();
    if (!s || !item || !this.canSubmit()) {
      return;
    }

    const answerPayload = this.buildAnswerPayload(item);
    this.submitting.set(true);
    this.errorMessage.set(null);

    try {
      const res = await firstValueFrom(
        this.practiceApi.submitAnswer(s.sessionId, {
          sessionItemId: item.sessionItemId,
          requestId: this.currentRequestId,
          answer: answerPayload,
          usedHint: this.hintRevealed(),
        }),
      );

      this.currentFeedback.set(res.grade);
      const isUnavailable = res.grade.gradeStatus === 'ProviderUnavailable';

      // Update local session snapshot cleanly
      this.session.update((prev) => {
        if (!prev) return prev;
        const updatedItems = prev.items.map((it) =>
          it.sessionItemId === item.sessionItemId
            ? {
                ...it,
                isAnswered: !isUnavailable,
                isCorrect: res.grade.isCorrect,
                score: res.grade.score,
                usedHint: res.grade.usedHint,
                accentWarning: res.grade.accentWarning,
                gradeStatus: res.grade.gradeStatus ?? 'Graded',
                lastFeedback: res.grade,
              }
            : it,
        );
        return {
          ...prev,
          answeredItems: res.answeredItems,
          correctItems: updatedItems.filter((i) => i.isAnswered && i.isCorrect).length,
          errorCount: updatedItems.filter((i) => i.isAnswered && !i.isCorrect).length,
          items: updatedItems,
        };
      });
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.submitting.set(false);
    }
  }

  protected async onNextOrFinish(): Promise<void> {
    const s = this.session();
    if (!s) return;

    const nextUnanswered = s.items.findIndex((it, idx) => idx > this.currentIndex() && !it.isAnswered);
    if (nextUnanswered >= 0) {
      this.selectItemIndex(nextUnanswered);
      return;
    }

    const anyUnanswered = s.items.findIndex((it) => !it.isAnswered);
    if (anyUnanswered >= 0) {
      this.selectItemIndex(anyUnanswered);
      return;
    }

    await this.finishSession();
  }

  protected async finishSession(): Promise<void> {
    const s = this.session();
    if (!s || this.completing()) return;

    this.completing.set(true);
    try {
      await firstValueFrom(this.practiceApi.completeSession(s.sessionId));
      void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
      await this.router.navigate(['/app/practice/results', s.sessionId]);
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.completing.set(false);
    }
  }

  protected onGlobalKeyDown(event: KeyboardEvent): void {
    const target = event.target as HTMLElement | null;
    const isTypingField =
      target?.tagName === 'INPUT' || target?.tagName === 'TEXTAREA' || target?.isContentEditable;

    const item = this.currentItem();
    if (!item) return;

    // Number keys 1–4 select MultipleChoice or TrueFalse when not typing
    if (!isTypingField && this.currentFeedback() === null) {
      if (item.prompt.type === 'MultipleChoice') {
        const num = Number.parseInt(event.key, 10);
        if (num >= 1 && num <= this.promptOptions().length) {
          event.preventDefault();
          this.selectedChoiceIndex.set(num - 1);
          return;
        }
      } else if (item.prompt.type === 'TrueFalse') {
        if (event.key === '1') {
          event.preventDefault();
          this.selectedBool.set(true);
          return;
        }
        if (event.key === '2') {
          event.preventDefault();
          this.selectedBool.set(false);
          return;
        }
      }
    }

    // Enter submits or advances when appropriate
    if (event.key === 'Enter' && !event.shiftKey) {
      if (this.currentFeedback() !== null) {
        event.preventDefault();
        void this.onNextOrFinish();
      } else if (this.canSubmit() && (!isTypingField || item.prompt.type === 'FillInBlank' || item.prompt.type === 'Translation')) {
        event.preventDefault();
        void this.onSubmit();
      }
    }
  }

  private buildAnswerPayload(item: ExerciseSessionItemDto): unknown {
    switch (item.prompt.type) {
      case 'MultipleChoice':
        return { selectedIndex: this.selectedChoiceIndex() };
      case 'TrueFalse':
        return { value: this.selectedBool() };
      case 'FillInBlank':
        return { answers: this.fillAnswers() };
      case 'Translation':
        return { text: this.translationText() };
      case 'WordOrder':
        return { orderedTokens: this.orderedTokens() };
      case 'Matching':
        return {
          pairs: Object.entries(this.matchedPairs()).map(([left, right]) => ({ left, right })),
        };
      case 'Conjugation':
        return { answers: this.conjugationAnswers() };
      case 'Dictation':
        return { text: this.dictationText() };
      case 'ReadingComprehension':
        return { answers: this.readingAnswers() };
      case 'ErrorCorrection':
        return { correctedText: this.errorCorrectionText() };
      case 'FreeWriting':
      case 'RoleplayPrompt':
        return { text: this.openAiDraft().text };
      case 'SpokenResponse':
        return {
          transcript: this.openAiDraft().text,
          audioBase64: this.openAiDraft().audioBase64,
          audioContentType: this.openAiDraft().audioContentType,
          consentGranted: this.openAiDraft().consentGranted,
        };
    }
  }
}
