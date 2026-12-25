import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, describe, expect, it } from 'vitest';
import { parseHandbookJson } from './handbook.models';
import { UiLessonHandbook } from './ui-lesson-handbook';
import { UiQuizletLearn } from '../quizlet-learn/ui-quizlet-learn';
import { UiMemoryMatchGrid } from '../memory-match-grid/ui-memory-match-grid';
import { UiCardSpeedBlitz } from '../card-speed-blitz/ui-card-speed-blitz';
import type { FlashcardItem } from '../flashcard-deck/ui-flashcard-deck';

const SAMPLE_CARDS: readonly FlashcardItem[] = [
  { target: 'Hola', translation: 'Привіт' },
  { target: 'Gracias', translation: 'Дякую' },
  { target: 'Adiós', translation: 'Бувай' },
  { target: 'Por favor', translation: 'Будь ласка' },
];

afterEach(() => {
  try {
    localStorage.removeItem('langlab.matchGridBest.v1.test-deck');
  } catch {
    /* ignore */
  }
});

describe('Quizlet-style study card games', () => {
  it('switches cleanly between Flashcards, Learn, Timed Match, and True/False Blitz inside HandbookGames', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    const handbook = parseHandbookJson(
      JSON.stringify({
        sections: [
          {
            id: 's1',
            title: 'Basics',
            blocks: [{ title: 'Phrases', examples: SAMPLE_CARDS }],
          },
        ],
      }),
    );
    fixture.componentRef.setInput('lessonId', 'lesson-quizlet-tabs');
    fixture.componentRef.setInput('title', 'Basics');
    fixture.componentRef.setInput('handbook', handbook);
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const tabs = Array.from(host.querySelectorAll<HTMLButtonElement>('#handbook-flashcards [role="tab"]'));
    expect(tabs).toHaveLength(4);
    expect(host.querySelector('ll-flashcard-deck')).not.toBeNull();

    tabs[1].click();
    fixture.detectChanges();
    expect(host.querySelector('ll-quizlet-learn')).not.toBeNull();

    tabs[2].click();
    fixture.detectChanges();
    expect(host.querySelector('ll-memory-match-grid')).not.toBeNull();

    tabs[3].click();
    fixture.detectChanges();
    expect(host.querySelector('ll-card-speed-blitz')).not.toBeNull();
  });

  it('advances a card from MCQ recognition to active recall and mastery in UiQuizletLearn', () => {
    const studied: string[] = [];
    const fixture = TestBed.createComponent(UiQuizletLearn);
    fixture.componentRef.setInput('cards', SAMPLE_CARDS.slice(0, 2));
    fixture.componentRef.setInput('targetLanguage', 'es');
    fixture.componentInstance.wordStudied.subscribe((w) => studied.push(w));
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    // Complete Stage 0 MCQ for both cards
    for (const expected of ['Привіт', 'Дякую']) {
      const btn = Array.from(host.querySelectorAll<HTMLButtonElement>('button')).find(
        (b) => b.textContent?.includes(expected),
      );
      expect(btn).toBeDefined();
      btn!.click();
      fixture.detectChanges();

      const nextBtn = Array.from(host.querySelectorAll<HTMLButtonElement>('[aria-live="polite"] button')).find(
        (b) => b.textContent?.includes('→'),
      );
      expect(nextBtn).toBeDefined();
      nextBtn!.click();
      fixture.detectChanges();
    }

    // Now on Stage 1 (active recall write) for first card ('Hola')
    const input = host.querySelector<HTMLInputElement>('input[type="text"]');
    expect(input).not.toBeNull();
    input!.value = 'hola';
    input!.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    input!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();
    // Press Enter again or click Next to advance & emit wordStudied
    input!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();

    expect(studied).toContain('Hola');
  });

  it('matches all pairs in UiMemoryMatchGrid and emits wordStudied with personal best saved', () => {
    const studied: string[] = [];
    const fixture = TestBed.createComponent(UiMemoryMatchGrid);
    fixture.componentRef.setInput('cards', SAMPLE_CARDS.slice(0, 3));
    fixture.componentRef.setInput('deckKey', 'test-deck');
    fixture.componentInstance.wordStudied.subscribe((w) => studied.push(w));
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const findTile = (label: string) =>
      Array.from(host.querySelectorAll<HTMLButtonElement>('button')).find(
        (b) => b.textContent?.trim() === label,
      );

    for (const pair of SAMPLE_CARDS.slice(0, 3)) {
      const t1 = findTile(pair.target);
      const t2 = findTile(pair.translation);
      expect(t1).toBeDefined();
      expect(t2).toBeDefined();
      t1!.click();
      fixture.detectChanges();
      t2!.click();
      fixture.detectChanges();
    }

    expect(studied).toEqual(['Hola', 'Gracias', 'Adiós']);
    expect(localStorage.getItem('langlab.matchGridBest.v1.test-deck')).not.toBeNull();
  });

  it('tracks answers, reveals true matches, and finishes cleanly in UiCardSpeedBlitz', () => {
    const studied: string[] = [];
    const fixture = TestBed.createComponent(UiCardSpeedBlitz);
    fixture.componentRef.setInput('cards', SAMPLE_CARDS);
    fixture.componentInstance.wordStudied.subscribe((w) => studied.push(w));
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    const cardsMap = new Map(SAMPLE_CARDS.map((c) => [c.target, c.translation]));

    for (let step = 0; step < SAMPLE_CARDS.length; step++) {
      const targetEl = host.querySelector<HTMLElement>('[lang="es"]');
      const target = targetEl?.textContent?.trim() ?? '';
      const boxes = Array.from(host.querySelectorAll<HTMLElement>('.grid.gap-2\\.5 p.font-extrabold'));
      const shownTranslation = boxes[1]?.textContent?.trim() ?? '';
      const isTrue = cardsMap.get(target) === shownTranslation;

      const actionBtns = Array.from(host.querySelectorAll<HTMLButtonElement>('.grid.grid-cols-2 button'));
      expect(actionBtns).toHaveLength(2);
      actionBtns[isTrue ? 0 : 1].click();
      fixture.detectChanges();

      const nextBtn = Array.from(host.querySelectorAll<HTMLButtonElement>('[aria-live="polite"] button')).find(
        (b) => b.textContent?.includes('→'),
      );
      expect(nextBtn).toBeDefined();
      nextBtn!.click();
      fixture.detectChanges();
    }

    expect(studied).toHaveLength(SAMPLE_CARDS.length);
  });
});
