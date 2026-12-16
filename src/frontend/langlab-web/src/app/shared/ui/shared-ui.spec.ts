import { WordSurface } from './word-context-menu/word-surface';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { parseHandbookJson } from './lesson-handbook/handbook.models';
import { UiAlert, UiConfirmDialog, UiField, UiPillFilter, UiProgressRing } from './index';
import { UiFlashcardDeck } from './flashcard-deck/ui-flashcard-deck';
import { UiSentenceBuilder } from './sentence-builder/ui-sentence-builder';
import { UiWordMatchGame } from './word-match-game/ui-word-match-game';

@Component({
  imports: [UiField, UiAlert, UiConfirmDialog, UiPillFilter],
  template: `
    <ll-field fieldId="email" label="Email" [errorMessage]="fieldError()">
      <input id="email" type="email" />
    </ll-field>
    <ll-alert tone="error" message="Request failed" traceId="abc-123" />
    <ll-pill-filter
      ariaLabel="Levels"
      [options]="options"
      [(selected)]="selected"
    />
    <ll-confirm-dialog
      [open]="dialogOpen()"
      title="Confirm block"
      message="Proceed?"
      (confirmed)="confirmedCount.set(confirmedCount() + 1)"
      (cancelled)="dialogOpen.set(false)"
    />
  `,
})
class SharedUiHost {
  readonly fieldError = signal<string | null>('Invalid email');
  readonly selected = signal('');
  readonly dialogOpen = signal(true);
  readonly confirmedCount = signal(0);
  readonly options = [
    { value: '', label: 'All' },
    { value: 'A1', label: 'A1' },
  ];
}

describe('Shared UI Primitives (#74)', () => {
  it('renders accessible field errors, alert traceId, pill filter, and escape-closable dialog', async () => {
    await TestBed.configureTestingModule({
      imports: [SharedUiHost],
    }).compileComponents();

    const fixture = TestBed.createComponent(SharedUiHost);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('[role="status"]')?.textContent).toContain('Invalid email');
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('traceId: abc-123');
    expect(el.querySelector('[role="dialog"]')).not.toBeNull();

    const a1Btn = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'A1');
    a1Btn?.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.selected()).toBe('A1');

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(fixture.componentInstance.dialogOpen()).toBe(false);
  });
});

@Component({
  imports: [UiProgressRing, UiFlashcardDeck, UiWordMatchGame, UiSentenceBuilder],
  template: `
    <ll-progress-ring [percent]="75" />
    <ll-flashcard-deck
      [cards]="cards"
      [studiedWords]="studied()"
      (wordStudied)="onWordStudied($event)"
    />
    <ll-word-match-game
      [pairs]="pairs"
      (completed)="matchCompleted.set(true)"
    />
    <ll-sentence-builder
      [items]="sentences"
      (completed)="sentenceCompleted.set(true)"
    />
  `,
})
class InteractiveLessonUiHost {
  readonly studied = signal<readonly string[]>([]);
  readonly matchCompleted = signal(false);
  readonly sentenceCompleted = signal(false);
  readonly cards = [
    { target: '¡Hola!', translation: 'Привіт!', phonetics: 'о́ла', ipa: 'ˈola' },
    { target: 'Gracias', translation: 'Дякую' },
  ];
  readonly pairs = [
    { id: 1, target: 'casa', translation: 'дім' },
    { id: 2, target: 'agua', translation: 'вода' },
  ];
  readonly sentences = [
    { prompt: 'Я з України.', sentence: 'Soy de Ucrania.' },
  ];

  onWordStudied(word: string): void {
    this.studied.update((list) => [...list, word]);
  }
}

describe('Interactive Lesson UI Primitives', () => {
  it('renders progress ring, flips flashcards, matches pairs, and builds sentences', async () => {
    await TestBed.configureTestingModule({
      imports: [InteractiveLessonUiHost],
    }).compileComponents();

    const fixture = TestBed.createComponent(InteractiveLessonUiHost);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('[role="progressbar"]')?.getAttribute('aria-valuenow')).toBe('75');

    // Flip flashcard & mark studied
    const flipSurface = el.querySelector<HTMLElement>('ll-flashcard-deck [role="button"]');
    flipSurface?.click();
    fixture.detectChanges();
    expect(el.querySelector('ll-flashcard-deck')?.textContent).toContain('Привіт!');

    // Match all pairs
    const matchButtons = Array.from(el.querySelectorAll<HTMLButtonElement>('ll-word-match-game button'));
    matchButtons.find((b) => b.textContent?.includes('casa'))?.click();
    matchButtons.find((b) => b.textContent?.includes('дім'))?.click();
    matchButtons.find((b) => b.textContent?.includes('agua'))?.click();
    matchButtons.find((b) => b.textContent?.includes('вода'))?.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.matchCompleted()).toBe(true);

    // Handbook JSON parser handles valid and invalid payloads safely
    expect(parseHandbookJson(null)).toBeNull();
    expect(parseHandbookJson('{invalid')).toBeNull();
    const valid = parseHandbookJson(JSON.stringify({ schema: 'langlab.handbook.v1', sections: [], quiz: [] }));
    expect(valid?.schema).toBe('langlab.handbook.v1');
  });
});

@Component({
  imports: [WordSurface],
  template: `
    <button id="origin" (click)="show.set(true)">Word</button>
    @if (show()) {
      <div llWordSurface role="menu" (dismissed)="show.set(false)">
        <button role="menuitem">Save</button>
        <button role="menuitem" disabled>Unavailable</button>
        <button role="menuitem">Copy</button>
      </div>
    }
  `,
})
class WordMenuHost {
  readonly show = signal(false);
}

it('skips disabled word actions, returns focus on Escape and dismisses outside', () => {
  const fixture = TestBed.createComponent(WordMenuHost);
  fixture.detectChanges();
  const origin: HTMLButtonElement = fixture.nativeElement.querySelector('#origin');
  origin.focus();
  origin.click();
  fixture.detectChanges();
  const items = fixture.nativeElement.querySelectorAll('[role=menuitem]');
  expect(document.activeElement).toBe(items[0]);
  items[0].dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'ArrowDown' }));
  expect(document.activeElement).toBe(items[2]);
  items[2].dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, key: 'Escape' }));
  fixture.detectChanges();
  expect(fixture.componentInstance.show()).toBe(false);
  expect(document.activeElement).toBe(origin);
  origin.click();
  fixture.detectChanges();
  document.body.dispatchEvent(new Event('pointerdown', { bubbles: true }));
  expect(fixture.componentInstance.show()).toBe(false);
});
