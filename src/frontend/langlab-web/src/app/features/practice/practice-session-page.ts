import { Component, computed, DestroyRef, effect, inject, signal, untracked } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { applyResult, submission } from './practice-attempt';
import { practiceShortcut } from './practice-shortcut';
import { normalizeHttpError } from '../../core/api/api-error.model';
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
export class PracticeSessionPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly practiceApi = inject(PracticeApiService);
  private readonly progressStore = inject(StudentProgressStore);
  private readonly sessionStore = inject(SessionStore);

  private readonly destroy = inject(DestroyRef);
  private readonly sessionId = toSignal(this.route.paramMap.pipe(map(params => params.get('id'))), {
    initialValue: this.route.snapshot.paramMap.get('id'),
  });
  private readonly source = rxResource({
    params: () => {
      const id = this.sessionId();
      return id ? { id, generation: this.sessionStore.sessionGeneration() } : undefined;
    },
    stream: ({ params }) => this.practiceApi.getSession(params.id),
  });
  protected readonly loading = this.source.isLoading;
  protected readonly uncertain = signal<ReturnType<typeof submission> | null>(null);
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
  protected readonly phase = computed(() => {
    if (this.loading()) return 'loading';
    if (this.completing() || this.session()?.status === 'Completed') return 'finishing';
    if (this.submitting()) return 'waiting';
    if (this.uncertain()) return 'unconfirmed';
    if (this.currentFeedback()?.gradeStatus === 'ProviderUnavailable') return 'unavailable';
    if (this.currentItem()?.isAnswered) return 'feedback';
    return this.canSubmit() ? 'answer' : 'ready';
  });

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
    if (!item || item.isAnswered || blockedByFeedback || this.submitting() || this.completing()) {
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

  constructor() {
    effect(() => {
      const session = this.source.hasValue() ? this.source.value() : null;
      const failed = this.source.error();
      untracked(() => {
        this.session.set(session);
        this.currentFeedback.set(null);
        this.uncertain.set(null);
        this.submitting.set(false);
        this.completing.set(false);
        this.errorMessage.set(failed ? 'common.errorGeneric' : null);
        if (!this.sessionId()) void this.router.navigate(['/app/practice']);
        else if (session?.status === 'Completed') {
          void this.router.navigate(['/app/practice/results', session.sessionId], { replaceUrl: true });
        } else if (session) this.selectItemIndex(session.currentItemIndex);
      });
    });
  }

  private current(session: ExerciseSessionDto, item?: ExerciseSessionItemDto) {
    return !this.destroy.destroyed && this.session() === session && this.sessionId() === session.sessionId &&
      this.source.hasValue() && (!item || this.currentItem() === item);
  }

  protected selectItemIndex(index: number): void {
    const s = this.session();
    if (!s || this.submitting() || this.completing() || this.uncertain() || index < 0 || index >= s.items.length) {
      return;
    }

    this.currentIndex.set(index);
    const item = s.items[index];
    this.hintRevealed.set(item.usedHint);
    this.currentFeedback.set(item.lastFeedback);
    this.errorMessage.set(null);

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
    const session = this.session();
    const item = this.currentItem();
    if (!session || !item || this.phase() !== 'unavailable') return;
    this.submitting.set(true);
    this.errorMessage.set(null);
    try {
      const result = await firstValueFrom(
        this.practiceApi.skipItem(session.sessionId, item.sessionItemId, 'provider_unavailable_or_skipped'),
      );
      if (!this.current(session, item)) return;
      if (result.sessionItemId !== item.sessionItemId || result.sessionId !== session.sessionId) throw new Error('Unexpected skip');
      this.submitting.set(false);
      this.session.set(applyResult(session, result));
      this.currentFeedback.set(null);
      await this.onNextOrFinish();
    } catch {
      if (this.current(session, item)) this.errorMessage.set('common.errorGeneric');
    } finally {
      if (this.current(session, item)) this.submitting.set(false);
    }
  }

  protected async onRetryAiGrading(): Promise<void> {
    if (this.phase() === 'unavailable') await this.onSubmit();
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
    const session = this.session();
    const item = this.currentItem();
    if (!session || !item || this.submitting() || this.completing() || (!this.canSubmit() && !this.uncertain())) return;
    const request = this.uncertain() ?? submission(item, {
      selectedChoiceIndex: this.selectedChoiceIndex(), selectedBool: this.selectedBool(),
      fillAnswers: this.fillAnswers(), translationText: this.translationText(), orderedTokens: this.orderedTokens(),
      matchedPairs: this.matchedPairs(), conjugationAnswers: this.conjugationAnswers(), dictationText: this.dictationText(),
      readingAnswers: this.readingAnswers(), errorCorrectionText: this.errorCorrectionText(), openAiDraft: this.openAiDraft(),
    }, this.hintRevealed());
    this.submitting.set(true);
    this.errorMessage.set(null);
    try {
      const result = await firstValueFrom(this.practiceApi.submitAnswer(session.sessionId, request));
      if (!this.current(session, item)) return;
      if (result.sessionItemId !== item.sessionItemId || result.sessionId !== session.sessionId) throw new Error('Unexpected result');
      this.currentFeedback.set(result.grade);
      this.uncertain.set(null);
      this.submitting.set(false);
      this.session.set(applyResult(session, result));
    } catch (error) {
      if (!this.current(session, item)) return;
      const { status } = normalizeHttpError(error);
      this.uncertain.set(!status || status === 408 || status === 429 || status >= 500 ? request : null);
      this.errorMessage.set('common.errorGeneric');
      this.submitting.set(false);
    }
  }

  protected async onNextOrFinish(): Promise<void> {
    const s = this.session();
    if (!s || this.phase() !== 'feedback') return;
    if (!this.allAnswered()) {
      this.selectItemIndex(s.currentItemIndex);
      return;
    }
    await this.finishSession();
  }

  protected async finishSession(): Promise<void> {
    const s = this.session();
    if (!s || !this.allAnswered() || this.completing()) return;

    this.completing.set(true);
    try {
      await firstValueFrom(this.practiceApi.completeSession(s.sessionId));
      if (!this.current(s)) return;
      void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
      await this.router.navigate(['/app/practice/results', s.sessionId]);
    } catch {
      if (this.current(s)) this.errorMessage.set('common.errorGeneric');
    } finally {
      if (this.current(s)) this.completing.set(false);
    }
  }

  protected onGlobalKeyDown(event: KeyboardEvent): void {
    const item = this.currentItem();
    if (!item || this.submitting() || this.completing()) return;
    const type = item.prompt.type;
    const count = type === 'MultipleChoice' ? this.promptOptions().length : type === 'TrueFalse' ? 2 : 0;
    const command = practiceShortcut(event, count);
    if (command === null) return;
    event.preventDefault();
    if (command === 'enter') {
      if (this.phase() === 'feedback') void this.onNextOrFinish();
      else if (this.phase() === 'answer') void this.onSubmit();
    } else if (!this.currentFeedback() && !this.uncertain() && !item.isAnswered) {
      if (type === 'TrueFalse') this.selectedBool.set(command === 0);
      else this.selectedChoiceIndex.set(command);
    }
  }
}
