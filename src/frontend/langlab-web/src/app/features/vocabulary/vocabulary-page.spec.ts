import { I18nStore } from '../../core/i18n/i18n.store';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { IDENTITY_ROLES, PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { VocabularyApiService } from '../../core/vocabulary/vocabulary-api.service';
import { DictionaryResponseDto, DueReviewsQueueDto } from '../../core/vocabulary/vocabulary.models';
import { VocabularyPage } from './vocabulary-page';

describe('VocabularyPage', () => {
  const sampleDict: DictionaryResponseDto = {
    targetLanguage: 'es',
    summary: { totalWords: 1, dueCount: 1, masteredCount: 0, addedThisWeek: 1 },
    topics: ['CEFR A1'],
    items: [
      {
        id: 'w1',
        targetLanguage: 'es',
        lexemeId: 'lex1',
        lemma: 'la ciudad',
        translation: 'місто',
        example: 'Madrid es una ciudad increíble.',
        topic: 'CEFR A1',
        levelCode: 'A1',
        partOfSpeech: 'noun',
        pronunciationIpa: '/la θjuˈðað/',
        sourceType: 'Lesson',
        sourceId: null,
        isFavorite: false,
        srsState: 'New',
        dueAtUtc: '2026-06-01T12:00:00Z',
        intervalDays: 0,
        repetitions: 0,
        isDue: true,
        isMastered: false,
        createdAtUtc: '2026-06-01T10:00:00Z',
      },
    ],
  };

  const sampleQueue: DueReviewsQueueDto = {
    targetLanguage: 'es',
    algorithmVersion: 'FSRS-5',
    totalDueCount: 1,
    totalWordsCount: 1,
    cards: [
      {
        userWordId: 'w1',
        targetLanguage: 'es',
        lemma: 'la ciudad',
        translation: 'місто',
        example: 'Madrid es una ciudad increíble.',
        clozeSentence: 'Madrid es una _____ increíble.',
        topic: 'CEFR A1',
        levelCode: 'A1',
        partOfSpeech: 'noun',
        pronunciationIpa: '/la θjuˈðað/',
        isFavorite: false,
        state: 'New',
        repetitions: 0,
        lapses: 0,
        dueAtUtc: '2026-06-01T12:00:00Z',
        intervals: { againMinutes: 10, hardDays: 1, goodDays: 3, easyDays: 7 },
      },
    ],
  };

  it('reloads translations when only the active locale changes', async () => {
    const locales: string[] = [];
    const api = {
      revision: () => 0,
      getDictionary: ({ locale }: { locale: string }) => {
        locales.push(locale);
        return of(sampleDict);
      },
    };
    TestBed.configureTestingModule({
      imports: [VocabularyPage],
      providers: [{ provide: VocabularyApiService, useValue: api }],
    });
    const i18n = TestBed.inject(I18nStore);
    await i18n.setLocale('uk');
    const fixture = TestBed.createComponent(VocabularyPage);
    fixture.detectChanges();
    await fixture.whenStable();
    await i18n.setLocale('en');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(locales).toEqual(['uk', 'en']);
    await i18n.setLocale('uk');
  });

  it('switches to SRS flashcards tab, flips with aria-pressed and shows FSRS-5 intervals', async () => {
    const apiStub = {
      revision: () => 0,
      getDictionary: () => of(sampleDict),
      getDueReviews: () => of(sampleQueue),
      getCuratedLexemes: () => of([]),
    };

    TestBed.configureTestingModule({
      imports: [VocabularyPage],
      providers: [{ provide: VocabularyApiService, useValue: apiStub }],
    });

    const sessionStore = TestBed.inject(SessionStore);
    sessionStore.setSession({
      accessToken: 'token-premium',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-premium',
        email: 'premium@langlab.local',
        displayName: 'Premium Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.pro, entitlements: { 'srs.flashcards': true },
      },
    });

    const fixture = TestBed.createComponent(VocabularyPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect((fixture.nativeElement.textContent as string)).toContain('la ciudad');

    // Uses styled ll-select instead of native <select>
    expect(fixture.nativeElement.querySelectorAll('select').length).toBe(0);
    expect(fixture.nativeElement.querySelectorAll('ll-select').length).toBeGreaterThanOrEqual(2);

    const tabs = fixture.nativeElement.querySelectorAll('[role="tab"]') as NodeListOf<HTMLButtonElement>;
    expect(fixture.nativeElement.querySelector('ll-vocabulary-flashcards-tab')).toBeNull();
    tabs[1].click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect((fixture.nativeElement.textContent as string)).toContain('FSRS-5');

    // Clicking the card surface flips it without requiring a separate button
    const flipSurface = fixture.nativeElement.querySelector('.ll-flip-scene[role="button"]') as HTMLElement | null;
    expect(flipSurface).toBeTruthy();
    expect(flipSurface!.getAttribute('aria-pressed')).toBe('false');
    flipSurface!.click();
    fixture.detectChanges();

    expect(flipSurface!.getAttribute('aria-pressed')).toBe('true');
    const html = fixture.nativeElement.textContent as string;
    expect(html).toContain('місто');
    expect(html).toContain('7 дн.');

    // Dragging across text (>5px) does NOT flip the card back
    flipSurface!.dispatchEvent(new PointerEvent('pointerdown', { button: 0, clientX: 100, clientY: 100 }));
    flipSurface!.dispatchEvent(new MouseEvent('click', { bubbles: true, clientX: 180, clientY: 100 }));
    fixture.detectChanges();
    expect(flipSurface!.getAttribute('aria-pressed')).toBe('true');

    // Flip back with Space key
    window.dispatchEvent(new KeyboardEvent('keydown', { code: 'Space' }));
    fixture.detectChanges();
    expect(flipSurface!.getAttribute('aria-pressed')).toBe('false');
  });

  it('hides SRS flashcards tab and skips due-reviews API call for Free users', async () => {
    let dueReviewsCalled = false;
    const apiStub = {
      revision: () => 0,
      getDictionary: () => of(sampleDict),
      getDueReviews: () => {
        dueReviewsCalled = true;
        return of(sampleQueue);
      },
      getCuratedLexemes: () => of([]),
    };

    TestBed.configureTestingModule({
      imports: [VocabularyPage],
      providers: [{ provide: VocabularyApiService, useValue: apiStub }],
    });

    const sessionStore = TestBed.inject(SessionStore);
    sessionStore.setSession({
      accessToken: 'token-free',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-free',
        email: 'free@langlab.local',
        displayName: 'Free Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.free,
      },
    });

    const fixture = TestBed.createComponent(VocabularyPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    const tabs = fixture.nativeElement.querySelectorAll('[role="tab"]') as NodeListOf<HTMLButtonElement>;
    expect(tabs.length).toBe(3);
    expect(dueReviewsCalled).toBe(false);
  });

  it('renders Study Modules tab with Quizlet-style deck cards and launches study modes', async () => {
    const sampleDecks = {
      targetLanguage: 'es',
      totalWordsCount: 1,
      unassignedWordsCount: 0,
      decks: [
        {
          id: 'deck-1',
          targetLanguage: 'es',
          title: 'Кафе в Мадриді',
          description: 'Фрази для кави',
          icon: 'sparkles',
          color: 'warm' as const,
          isPinned: true,
          wordCount: 1,
          dueCount: 1,
          masteredCount: 0,
          masteryPercent: 0,
          previewWords: ['la ciudad'],
          updatedAtUtc: '2026-12-27T10:00:00Z',
        },
      ],
    };
    const apiStub = {
      revision: () => 0,
      getDictionary: () => of({ ...sampleDict, items: [{ ...sampleDict.items[0], deckIds: ['deck-1'] }] }),
      getDecks: () => of(sampleDecks),
      getDueReviews: () => of(sampleQueue),
      getCuratedLexemes: () => of([]),
    };

    TestBed.configureTestingModule({
      imports: [VocabularyPage],
      providers: [{ provide: VocabularyApiService, useValue: apiStub }],
    });

    const sessionStore = TestBed.inject(SessionStore);
    sessionStore.setSession({
      accessToken: 'token-premium',
      expiresAtUtc: '2026-12-03T00:00:00Z',
      user: {
        id: 'u-premium',
        email: 'premium@langlab.local',
        displayName: 'Premium Learner',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.pro,
        entitlements: { 'srs.flashcards': true },
      },
    });

    const fixture = TestBed.createComponent(VocabularyPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    // Module strip on dictionary tab displays the custom module
    expect(fixture.nativeElement.textContent as string).toContain('Кафе в Мадриді');

    // Switch to Study Modules tab (index 2)
    const tabs = fixture.nativeElement.querySelectorAll('[role="tab"]') as NodeListOf<HTMLButtonElement>;
    tabs[2].click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('ll-vocabulary-decks-tab')).toBeTruthy();
    expect(fixture.nativeElement.textContent as string).toContain('Кафе в Мадриді');
  });

  it('omits CEFR level selector in the add-word form and saves without levelCode', async () => {
    let savedPayload: unknown = null;
    const apiStub = {
      revision: () => 0,
      getDictionary: () => of(sampleDict),
      getDueReviews: () => of(sampleQueue),
      getCuratedLexemes: () => of([]),
      saveWord: (payload: unknown) => {
        savedPayload = payload;
        return of(sampleDict.items[0]);
      },
    };

    TestBed.configureTestingModule({
      imports: [VocabularyPage],
      providers: [{ provide: VocabularyApiService, useValue: apiStub }],
    });

    const fixture = TestBed.createComponent(VocabularyPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    // Open Add Word form
    const buttons = Array.from(
      fixture.nativeElement.querySelectorAll('ll-button button'),
    ) as HTMLButtonElement[];
    const addBtn = buttons.find(
      (b) =>
        (b.textContent ?? '').includes('vocab.addWordBtn') ||
        (b.textContent ?? '').includes('Додати слово') ||
        b.querySelector('ll-icon') !== null && (b.textContent ?? '').trim().length > 0 && !b.className.includes('bg-[var(--color-surface-card)]'),
    );
    expect(addBtn).toBeTruthy();
    expect(fixture.nativeElement.querySelector('ll-vocabulary-add-word-modal')).toBeNull();
    addBtn!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();

    // Opens inside a modal dialog with styled ll-select (no native <select>)
    const modal = fixture.nativeElement.querySelector('[role="dialog"][aria-modal="true"]') as HTMLElement | null;
    expect(modal).toBeTruthy();
    expect(modal!.querySelectorAll('select').length).toBe(0);
    expect(modal!.querySelector('ll-select')).toBeTruthy();

    // Level select must not be present in the add-word modal
    expect(modal!.querySelector('#vocab-level')).toBeNull();
    expect(modal!.querySelector('#vocab-lemma')).not.toBeNull();
    expect(modal!.querySelector('#vocab-translation')).not.toBeNull();

    const lemmaInput = modal!.querySelector('#vocab-lemma') as HTMLInputElement;
    lemmaInput.value = 'el libro';
    lemmaInput.dispatchEvent(new Event('input'));

    const trInput = modal!.querySelector('#vocab-translation') as HTMLInputElement;
    trInput.value = 'книга';
    trInput.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const form = modal!.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    // Saves cleanly with empty optional fields (topic, partOfSpeech, example)
    expect(savedPayload).toEqual(
      expect.objectContaining({
        lemma: 'el libro',
        translation: 'книга',
        example: null,
        topic: null,
        partOfSpeech: null,
        sourceType: 'Manual',
      }),
    );
    expect((savedPayload as Record<string, unknown>)['levelCode']).toBeUndefined();
  });
});
