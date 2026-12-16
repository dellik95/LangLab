import { I18nStore } from '../../../core/i18n/i18n.store';
import { UiTabs, UiTabItem } from '../tabs/ui-tabs';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { Component, computed, DestroyRef, effect, inject, input, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SpeechService } from '../../../core/speech/speech.service';
import { resolveThemeImageUrl } from '../../../core/theme/theme-image.pipe';
import { ThemeService } from '../../../core/theme/theme.service';
import { UiAudioControls } from '../audio-controls/ui-audio-controls';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiCheckbox } from '../checkbox/ui-checkbox';
import { CharPaletteInput } from '../char-palette-input/char-palette-input';
import { UiFlashcardDeck } from '../flashcard-deck/ui-flashcard-deck';
import { UiIcon, UiIconName } from '../icon/ui-icon';
import { UiLink } from '../link/ui-link';
import { UiProgressRing } from '../progress-ring/ui-progress-ring';
import { SentenceBuilderItem, UiSentenceBuilder } from '../sentence-builder/ui-sentence-builder';
import { TargetText } from '../target-text/target-text';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';
import { UiWordMatchGame, WordPairItem } from '../word-match-game/ui-word-match-game';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import {
  EMPTY_PROGRESS_STATE,
  handbookFlashcards,
  HandbookAlphabetLetter,
  HandbookDocument,
  HandbookPromptExercise,
  HandbookTable,
  LessonProgressChangeEvent,
  LessonProgressState,
  MatchAttempt,
  SentenceAttempt,
  TrainerChange,
  normalizeAnswer,
  parseProgressState,
} from './handbook.models';

const HERO_IMAGES = [
  '/images/course-cover-spain.jpg',
  '/images/hero-spain.jpg',
  '/images/onboarding-arch.jpg',
] as const;


@Component({
  selector: 'll-lesson-handbook',
  imports: [
    CharPaletteInput,
    NgOptimizedImage,
    TargetText,
    TranslatePipe,
    UiAudioControls,
    UiBadge,
    UiButton,
    UiTabs,
    UiCheckbox,
    UiFlashcardDeck,
    UiIcon,
    UiInteractiveText,
    UiLink,
    UiProgressRing,
    UiSentenceBuilder,
    UiWordMatchGame,
  ],
  templateUrl: './ui-lesson-handbook.html',
})
export class UiLessonHandbook {
  private readonly themeService = inject(ThemeService);
  readonly lessonId = input.required<string>();
  readonly title = input.required<string>();
  readonly summary = input<string>('');
  readonly moduleTitle = input<string>('');
  readonly targetLanguage = input<string>('es');
  readonly handbook = input.required<HandbookDocument>();
  readonly initialStateJson = input<string | null>(null);
  readonly initialCompleted = input(false);
  readonly savingProgress = input(false);
  readonly nextLessonId = input<string | null>(null);

  readonly progressChange = output<LessonProgressChangeEvent>();

  private readonly speech = inject(SpeechService);
  private readonly wordContextMenu = inject(WordContextMenuService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = signal<LessonProgressState>({ ...EMPTY_PROGRESS_STATE });
  protected readonly isCompleted = signal(false);
  protected readonly showPhonetics = signal(true);
  protected readonly settingsOpen = signal(false);
  protected readonly selectedLetterIndex = signal(0);
  private readonly sectionCollapseOverrides = signal<ReadonlyMap<string, boolean>>(new Map());
  private readonly i18n = inject(I18nStore);
  protected readonly activePracticeTab = signal<string>('reading');
  protected readonly practiceTabs = computed<UiTabItem[]>(() => {
    const practice = this.handbook().practice;
    const tabs: UiTabItem[] = [];
    if (!practice) return tabs;
    if (practice.words.length) tabs.push({ id: 'reading', icon: '🔊',
      label: this.i18n.translate('lesson.tabReading'), badge: practice.words.length });
    if (practice.gaps.length) tabs.push({ id: 'gaps', icon: '🧩',
      label: this.i18n.translate('lesson.tabGaps'), badge: `${this.state().gapSolved.length}/${practice.gaps.length}` });
    if (practice.translations.length) tabs.push({ id: 'translations', icon: '🌐',
      label: this.i18n.translate('lesson.tabTranslations'), badge: `${this.state().translationSolved.length}/${practice.translations.length}` });
    return tabs;
  });
  protected readonly revealedTranslations = signal<ReadonlySet<number>>(new Set());
  protected readonly revealedGaps = signal<ReadonlySet<number>>(new Set());
  protected readonly activeGapIndex = signal<number | null>(null);
  protected readonly activeTranslationIndex = signal<number | null>(null);
  private readonly languageRegistry = inject(LanguageRegistryStore);
  protected readonly specialChars = computed(() => this.languageRegistry.findByCode(this.targetLanguage()).specialChars);
  protected readonly speechSupported = this.speech.supported;

  private lastHydratedKey = '';
  private currentLessonId?: string;

  constructor() {
    this.destroyRef.onDestroy(() => this.speech.stop());

    effect(() => {
      const key = `${this.lessonId()}|${this.initialStateJson() ?? ''}|${this.initialCompleted()}`;
      if (key === this.lastHydratedKey) {
        return;
      }
      this.lastHydratedKey = key;
      this.state.set(parseProgressState(this.initialStateJson()));
      this.isCompleted.set(this.initialCompleted());
      this.selectedLetterIndex.set(0);
      if (this.currentLessonId !== this.lessonId()) {
        this.currentLessonId = this.lessonId();
        this.sectionCollapseOverrides.set(new Map());
      }
      this.revealedTranslations.set(new Set());
      this.revealedGaps.set(new Set());

    });
  }

  protected readonly heroImage = computed(() => {
    const custom = this.handbook().heroImageUrl?.trim();
    if (custom) {
      return resolveThemeImageUrl(custom, this.themeService.isDark());
    }
    const id = this.lessonId();
    let hash = 0;
    for (let i = 0; i < id.length; i++) {
      hash = (hash * 31 + id.charCodeAt(i)) % HERO_IMAGES.length;
    }
    return resolveThemeImageUrl(HERO_IMAGES[Math.abs(hash) % HERO_IMAGES.length], this.themeService.isDark());
  });

  protected readonly alphabetLetters = computed<readonly HandbookAlphabetLetter[]>(() => {
    for (const sec of this.handbook().sections) {
      if (sec.letters && sec.letters.length > 0) {
        return sec.letters;
      }
    }
    return [];
  });

  protected readonly selectedLetter = computed<HandbookAlphabetLetter | null>(() => {
    const letters = this.alphabetLetters();
    if (letters.length === 0) return null;
    const idx = Math.min(this.selectedLetterIndex(), letters.length - 1);
    return letters[idx] ?? null;
  });

  protected calloutIcon(tone: string): UiIconName {
    switch (tone) {
      case 'culture':
        return 'globe';
      case 'warning':
        return 'alert-triangle';
      case 'grammar':
        return 'book-open';
      default:
        return 'lightbulb';
    }
  }

  protected calloutClasses(tone: string): string {
    switch (tone) {
      case 'culture':
        return 'border-[var(--color-info)]/30 bg-[var(--color-pastel-sky,var(--color-primary-soft))]/55 text-[var(--color-text-primary)]';
      case 'warning':
        return 'border-[var(--color-warning)]/40 bg-[var(--color-warning-soft)]/50 text-[var(--color-text-primary)]';
      case 'grammar':
        return 'border-[var(--color-primary)]/30 bg-[var(--color-pastel-lavender)] text-[var(--color-text-primary)]';
      default:
        return 'border-[var(--color-success)]/35 bg-[var(--color-success-soft)]/45 text-[var(--color-text-primary)]';
    }
  }

  protected speakerInitials(speaker: string): string {
    const clean = (speaker || '?').trim();
    return clean.slice(0, 2).toUpperCase();
  }

  protected readonly flashcards = computed(() => handbookFlashcards(this.handbook()));

  // Extract 5 crisp pairs for the Match-the-Pairs game
  protected readonly matchPairs = computed<readonly WordPairItem[]>(() =>
    this.flashcards()
      .filter((c) => c.target.length <= 42 && c.translation.length <= 54)
      .slice(0, 5)
      .map((c, idx) => ({ id: idx + 1, target: c.target, translation: c.translation })),
  );

  // Extract 3 multi-word sentences for the Sentence Builder game
  protected readonly sentenceBuilderItems = computed<readonly SentenceBuilderItem[]>(() => {
    const hb = this.handbook();
    const candidates: SentenceBuilderItem[] = [];
    const seen = new Set<string>();

    const tryAdd = (prompt: string, sentence: string) => {
      const words = sentence.trim().split(/\s+/).filter((w) => w.length > 0);
      if (words.length < 3 || words.length > 7 || !prompt.trim()) return;
      const key = sentence.toLowerCase();
      if (seen.has(key)) return;
      seen.add(key);
      candidates.push({ prompt: prompt.trim(), sentence: sentence.trim() });
    };

    for (const tr of hb.practice?.translations ?? []) {
      tryAdd(tr.prompt, tr.solution);
    }

    if (candidates.length < 3) {
      for (const card of this.flashcards()) {
        tryAdd(card.translation, card.target);
      }
    }

    return candidates.slice(0, 3);
  });

  protected readonly hasGames = computed(
    () => this.matchPairs().length >= 3 || this.sentenceBuilderItems().length > 0,
  );

  protected readonly hasPractice = computed(() => {
    const p = this.handbook().practice;
    return Boolean(p && (p.words.length > 0 || p.gaps.length > 0 || p.translations.length > 0));
  });

  protected readonly quizScore = computed(() => {
    const quiz = this.handbook().quiz;
    const answers = this.state().quizAnswers;
    let correct = 0;
    let answered = 0;
    quiz.forEach((q, idx) => {
      const chosen = answers[String(idx)];
      if (chosen !== undefined) {
        answered++;
        if (chosen === q.answer) {
          correct++;
        }
      }
    });
    return { correct, answered, total: quiz.length };
  });

  protected readonly totalActivities = computed(() => {
    const hb = this.handbook();
    let total = hb.sections.length;
    if (this.matchPairs().length >= 3) total += 1;
    if (this.sentenceBuilderItems().length > 0) total += 1;
    if (hb.practice && hb.practice.gaps.length > 0) total += Math.min(hb.practice.gaps.length, 6);
    if (hb.practice && hb.practice.translations.length > 0) total += Math.min(hb.practice.translations.length, 6);
    if (hb.quiz.length > 0) total += hb.quiz.length;
    if (hb.mission) total += 1;
    return Math.max(1, total);
  });

  protected readonly completedActivities = computed(() => {
    const hb = this.handbook();
    const st = this.state();
    let done = st.completedSections.filter((id) => hb.sections.some((s) => s.id === id)).length;
    if (this.matchPairs().length >= 3 && st.matchGameDone) done += 1;
    if (this.sentenceBuilderItems().length > 0 && st.sentenceGameDone) done += 1;
    if (hb.practice) {
      done += Math.min(st.gapSolved.length, Math.min(hb.practice.gaps.length, 6));
      done += Math.min(st.translationSolved.length, Math.min(hb.practice.translations.length, 6));
    }
    done += this.quizScore().answered;
    if (hb.mission && (st.missionText.trim().length >= 10 || st.missionCriteria.length > 0)) {
      done += 1;
    }
    return Math.min(done, this.totalActivities());
  });

  protected readonly progressPercent = computed(() => {
    if (this.isCompleted()) {
      return 100;
    }
    return Math.min(100, Math.round((this.completedActivities() / this.totalActivities()) * 100));
  });

  protected isSectionCollapsed(sectionId: string): boolean {
    return this.sectionCollapseOverrides().get(sectionId) ?? this.isSectionCompleted(sectionId);
  }

  protected toggleSectionCollapsed(sectionId: string): void {
    const collapsed = !this.isSectionCollapsed(sectionId);
    this.sectionCollapseOverrides.update((overrides) => new Map(overrides).set(sectionId, collapsed));
  }

  protected isSectionCompleted(sectionId: string): boolean {
    return this.state().completedSections.includes(sectionId);
  }

  protected toggleSectionCompleted(sectionId: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.completedSections.includes(sectionId);
        const completedSections = exists
          ? prev.completedSections.filter((id) => id !== sectionId)
          : [...prev.completedSections, sectionId];
        return { ...prev, completedSections };
      },
      `handbook-${sectionId}`,
    );
  }

  protected isWordStudied(word: string): boolean {
    return this.state().studiedWords.includes(word);
  }

  protected markWordStudiedFromDeck(word: string): void {
    if (this.isWordStudied(word)) return;
    this.updateState(
      (prev) => ({
        ...prev,
        studiedWords: [...prev.studiedWords, word],
      }),
      'handbook-flashcards',
    );
  }

  protected toggleWordStudied(word: string, speak = false, anchorId?: string): void {
    if (speak) {
      this.speak(word);
    }
    this.updateState(
      (prev) => {
        const exists = prev.studiedWords.includes(word);
        const studiedWords = exists
          ? prev.studiedWords.filter((w) => w !== word)
          : [...prev.studiedWords, word];
        return { ...prev, studiedWords };
      },
      anchorId,
    );
  }

  protected onMatchAttempt(change: TrainerChange<MatchAttempt>): void {
    this.updateState(prev => ({ ...prev, matchAttempt: change.attempt, matchGameDone: change.completed }),
      'handbook-games', change.reset);
  }

  protected onSentenceAttempt(change: TrainerChange<SentenceAttempt>): void {
    this.updateState(prev => ({ ...prev, sentenceAttempt: change.attempt, sentenceGameDone: change.completed }),
      'handbook-games', change.reset);
  }

  protected readonly activeSpeakingText = computed(() =>
    this.speech.isSpeaking() ? this.speech.speakingText() : null,
  );

  protected isSpeaking(text: string): boolean {
    return this.speech.isSpeakingText(text);
  }

  protected speak(text: string): void {
    void this.speech.speak(text, this.targetLanguage());
  }

  protected isTargetLanguageText(text: string): boolean {
    return this.wordContextMenu.isTargetLanguageText(text, this.targetLanguage());
  }

  protected readingText(cell: string, table: HandbookTable, column: number): string {
    if (table.readingColumns != null) {
      if (!table.readingColumns.includes(column)) return '';
    } else {
      // Older imports omitted the author's reading columns.
      const header = table.headers[column]?.trim() ?? '';
      if (/^(Використання|Вимова|Голосна|День|Звук|Знак|Значення|Комбінація|Літери|Наголос|Особа|Переклад|Правило|Практика|Символ|Ситуація|Тема|Тип|Українська|Хто говорить|Category|Combination|Day|English|Function|Letter|Letters|Meaning|Note|Notes|Person|Practice|Pronunciation|Rule|Sign|Situation|Sound|Speaker|Stress|Symbol|Topic|Translation|Type|Ukrainian|Usage|Vowel)$/iu.test(header)) return '';
    }
    const term = cell.split(/\s+[—–-]\s+(?=[^—–]*\p{Script=Cyrillic})/u, 1)[0].trim();
    if (!term || /^\[.*\]$|^\/.*\/$/u.test(term)) return '';
    return this.wordContextMenu.isTargetLanguageText(term, this.targetLanguage()) ? term : '';
  }

  protected scrollToSection(elementId: string): void {
    if (typeof document === 'undefined') return;
    document.getElementById(elementId)?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  // Gap-fill exercises
  protected gapInputValue(index: number): string {
    return this.state().gapInputs[String(index)] ?? '';
  }

  protected onGapInput(index: number, event: Event): void {
    const val = (event.target as HTMLInputElement).value;
    this.updateState(
      (prev) => ({
        ...prev,
        gapInputs: { ...prev.gapInputs, [String(index)]: val },
      }),
      'handbook-practice',
    );
  }

  protected insertCharIntoActiveGap(ch: string): void {
    const idx = this.activeGapIndex() ?? 0;
    const current = this.gapInputValue(idx);
    this.updateState(
      (prev) => ({
        ...prev,
        gapInputs: { ...prev.gapInputs, [String(idx)]: `${current}${ch}` },
      }),
      'handbook-practice',
    );
  }

  protected isGapSolved(index: number): boolean {
    return this.state().gapSolved.includes(index);
  }

  protected isGapRevealed(index: number): boolean {
    return this.revealedGaps().has(index);
  }

  private matchesPromptAnswer(input: string, item: HandbookPromptExercise): boolean {
    const current = normalizeAnswer(input);
    if (current.length === 0) return false;
    if (current === normalizeAnswer(item.solution)) return true;
    return (item.accepted ?? []).some((alt) => normalizeAnswer(alt) === current);
  }

  protected checkGap(index: number, gap: HandbookPromptExercise): void {
    if (this.matchesPromptAnswer(this.gapInputValue(index), gap)) {
      this.updateState(
        (prev) => ({
          ...prev,
          gapSolved: prev.gapSolved.includes(index) ? prev.gapSolved : [...prev.gapSolved, index],
        }),
        'handbook-practice',
      );
    } else {
      this.revealedGaps.update((set) => new Set([...set, index]));
    }
  }

  protected revealGap(index: number, solution: string): void {
    this.revealedGaps.update((set) => new Set([...set, index]));
    this.updateState(
      (prev) => ({
        ...prev,
        gapInputs: { ...prev.gapInputs, [String(index)]: solution },
        gapSolved: prev.gapSolved.includes(index) ? prev.gapSolved : [...prev.gapSolved, index],
      }),
      'handbook-practice',
    );
  }

  // Translation exercises
  protected translationInputValue(index: number): string {
    return this.state().translationInputs[String(index)] ?? '';
  }

  protected onTranslationInput(index: number, event: Event): void {
    const val = (event.target as HTMLInputElement).value;
    this.updateState(
      (prev) => ({
        ...prev,
        translationInputs: { ...prev.translationInputs, [String(index)]: val },
      }),
      'handbook-practice',
    );
  }

  protected insertCharIntoActiveTranslation(ch: string): void {
    const idx = this.activeTranslationIndex() ?? 0;
    const current = this.translationInputValue(idx);
    this.updateState(
      (prev) => ({
        ...prev,
        translationInputs: { ...prev.translationInputs, [String(idx)]: `${current}${ch}` },
      }),
      'handbook-practice',
    );
  }

  protected isTranslationSolved(index: number): boolean {
    return this.state().translationSolved.includes(index);
  }

  protected isTranslationRevealed(index: number): boolean {
    return this.revealedTranslations().has(index);
  }

  protected checkTranslation(index: number, tr: HandbookPromptExercise): void {
    if (this.matchesPromptAnswer(this.translationInputValue(index), tr)) {
      this.updateState(
        (prev) => ({
          ...prev,
          translationSolved: prev.translationSolved.includes(index)
            ? prev.translationSolved
            : [...prev.translationSolved, index],
        }),
        'handbook-practice',
      );
    } else {
      this.revealedTranslations.update((set) => new Set([...set, index]));
    }
  }

  protected revealTranslation(index: number, solution: string): void {
    this.revealedTranslations.update((set) => new Set([...set, index]));
    this.updateState(
      (prev) => ({
        ...prev,
        translationInputs: { ...prev.translationInputs, [String(index)]: solution },
        translationSolved: prev.translationSolved.includes(index)
          ? prev.translationSolved
          : [...prev.translationSolved, index],
      }),
      'handbook-practice',
    );
  }

  // Self-check Quiz
  protected quizChoice(questionIndex: number): number | undefined {
    return this.state().quizAnswers[String(questionIndex)];
  }

  protected selectQuizOption(questionIndex: number, optionIndex: number): void {
    this.updateState(
      (prev) => ({
        ...prev,
        quizAnswers: { ...prev.quizAnswers, [String(questionIndex)]: optionIndex },
      }),
      'handbook-quiz',
    );
  }

  protected resetQuiz(): void {
    this.updateState(
      (prev) => ({
        ...prev,
        quizAnswers: {},
      }),
      'handbook-quiz',
    );
  }

  // Review checklist
  protected isChecklistItemDone(key: string): boolean {
    return this.state().checklistDone.includes(key);
  }

  protected toggleChecklistItem(key: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.checklistDone.includes(key);
        const checklistDone = exists
          ? prev.checklistDone.filter((k) => k !== key)
          : [...prev.checklistDone, key];
        return { ...prev, checklistDone };
      },
      'handbook-review',
    );
  }

  // Practical Mission
  protected isMissionCriterionChecked(index: number): boolean {
    return this.state().missionCriteria.includes(index);
  }

  protected toggleMissionCriterion(index: number): void {
    this.updateState(
      (prev) => {
        const exists = prev.missionCriteria.includes(index);
        const missionCriteria = exists
          ? prev.missionCriteria.filter((i) => i !== index)
          : [...prev.missionCriteria, index];
        return { ...prev, missionCriteria };
      },
      'handbook-mission',
    );
  }

  protected onMissionTextChange(text: string): void {
    this.updateState((prev) => ({ ...prev, missionText: text }), 'handbook-mission');
  }

  protected markLessonCompleted(): void {
    const allSectionIds = this.handbook().sections.map((s) => s.id);
    this.isCompleted.set(true);
    this.state.update((prev) => ({
      ...prev,
      completedSections: Array.from(new Set([...prev.completedSections, ...allSectionIds])),
    }));
    this.emitProgress(true);
  }

  private updateState(
    updater: (prev: LessonProgressState) => LessonProgressState,
    anchorId?: string,
    resetTrainer = false,
  ): void {
    if (resetTrainer) this.isCompleted.set(false);
    this.state.update((prev) => {
      const next = updater(prev);
      return anchorId ? { ...next, lastAnchorId: anchorId } : next;
    });
    this.emitProgress(this.isCompleted(), resetTrainer);
  }

  private emitProgress(completed: boolean, resetTrainer = false): void {
    const percent = completed ? 100 : this.progressPercent();
    const currentState = this.state();
    this.progressChange.emit({
      resetTrainer,
      progressPercent: percent,
      isCompleted: completed || percent >= 100,
      stateJson: JSON.stringify(currentState),
      lastSectionId: currentState.lastAnchorId ?? null,
    });
  }
}
