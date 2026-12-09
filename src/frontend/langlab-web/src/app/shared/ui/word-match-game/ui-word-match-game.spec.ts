import { TestBed } from '@angular/core/testing';
import { UiWordMatchGame, WordPairItem } from './ui-word-match-game';

describe('UiWordMatchGame (arrow matching & explicit audio)', () => {
  const samplePairs: readonly WordPairItem[] = [
    { id: 1, target: 'hola', translation: 'привіт' },
    { id: 2, target: 'gracias', translation: 'дякую' },
    { id: 3, target: 'adiós', translation: 'бувай' },
  ];

  it('does not auto-play audio when selecting a left card, only on explicit speaker click', () => {
    TestBed.configureTestingModule({
      imports: [UiWordMatchGame],
    });

    const fixture = TestBed.createComponent(UiWordMatchGame);
    fixture.componentRef.setInput('pairs', samplePairs);
    fixture.detectChanges();

    const spoken: string[] = [];
    fixture.componentInstance.speakRequested.subscribe((t) => spoken.push(t));

    // Clicking the left card button selects it WITHOUT triggering audio
    const leftTextBtn = fixture.nativeElement.querySelector('button[aria-pressed]') as HTMLButtonElement;
    leftTextBtn.click();
    fixture.detectChanges();
    expect(spoken.length).toBe(0);

    // Clicking the explicit speaker button triggers audio
    const speakBtn = fixture.nativeElement.querySelector('button[data-speak-btn="true"]') as HTMLButtonElement;
    speakBtn.click();
    fixture.detectChanges();
    expect(spoken).toEqual(['hola']);
  });

  it('renders SVG arrow overlay and port dots and emits completed when all pairs are matched', () => {
    TestBed.configureTestingModule({
      imports: [UiWordMatchGame],
    });

    const fixture = TestBed.createComponent(UiWordMatchGame);
    fixture.componentRef.setInput('pairs', samplePairs);
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('svg')).not.toBeNull();
    expect(fixture.nativeElement.querySelectorAll('[data-left-port]').length).toBe(3);
    expect(fixture.nativeElement.querySelectorAll('[data-right-port]').length).toBe(3);

    let completedFired = false;
    fixture.componentInstance.completed.subscribe(() => {
      completedFired = true;
    });

    const cmp = fixture.componentInstance as unknown as {
      selectLeft: (item: WordPairItem) => void;
      selectRight: (item: WordPairItem) => void;
    };
    for (const pair of samplePairs) {
      cmp.selectLeft(pair);
      cmp.selectRight(pair);
    }
    expect(completedFired).toBe(true);
  });
});
