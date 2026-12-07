import { TestBed } from '@angular/core/testing';
import { LexemeLookupDto, WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';
import { UiInteractiveText } from './ui-interactive-text';

describe('UiInteractiveText (#122 Tap-to-Translate & Save)', () => {
  const sampleLookup: LexemeLookupDto = {
    term: 'ciudad',
    lemma: 'la ciudad',
    targetLanguage: 'es',
    translation: 'місто',
    partOfSpeech: 'noun',
    levelCode: 'A1',
    pronunciationIpa: '/la θjuˈðað/',
    grammarNote: 'Іменник жіночого роду.',
    contextExample: 'Madrid es una ciudad increíble.',
    source: 'Lexeme',
    lexemeId: 'lex-1',
    savedUserWordId: null,
  };

  it('tokenizes Spanish sentence with lang="es", opens popover on click, saves word, and closes on Escape', async () => {
    let lookupCalls = 0;
    let saveCalls = 0;
    const lookupStub = {
      lookup: async () => {
        lookupCalls++;
        return sampleLookup;
      },
      saveToDictionary: async (dto: LexemeLookupDto) => {
        saveCalls++;
        return { ...dto, savedUserWordId: 'uw-99' };
      },
    };

    TestBed.configureTestingModule({
      imports: [UiInteractiveText],
      providers: [{ provide: WordLookupService, useValue: lookupStub }],
    });

    const fixture = TestBed.createComponent(UiInteractiveText);
    fixture.componentRef.setInput('text', 'Madrid es una ciudad increíble.');
    fixture.componentRef.setInput('targetLanguage', 'es');
    fixture.detectChanges();

    const wordButtons = Array.from(
      fixture.nativeElement.querySelectorAll('[role="button"][lang="es"]'),
    ) as HTMLElement[];
    const ciudadBtn = wordButtons.find((b) => b.textContent?.trim() === 'ciudad');
    expect(ciudadBtn).toBeTruthy();

    // Click word -> opens dialog popover
    ciudadBtn!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(lookupCalls).toBe(1);
    const dialog = fixture.nativeElement.querySelector('[role="dialog"]') as HTMLElement | null;
    expect(dialog).toBeTruthy();
    expect(dialog!.textContent).toContain('la ciudad');
    expect(dialog!.textContent).toContain('місто');

    // Click "+ Save" button -> marks as saved
    const saveBtn = Array.from(dialog!.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('У словник'),
    ) as HTMLButtonElement | undefined;
    expect(saveBtn).toBeTruthy();
    saveBtn!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(saveCalls).toBe(1);
    expect(dialog!.textContent).toContain('У словнику');

    // Escape closes popover
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();
  });

  it('opens word context menu on right-click with exact token and sentence context', () => {
    const lookupStub = {
      lookup: async () => sampleLookup,
      saveToDictionary: async (dto: LexemeLookupDto) => ({ ...dto, savedUserWordId: 'uw-99' }),
    };

    TestBed.configureTestingModule({
      imports: [UiInteractiveText],
      providers: [{ provide: WordLookupService, useValue: lookupStub }],
    });

    const menuService = TestBed.inject(WordContextMenuService);
    menuService.close();

    const fixture = TestBed.createComponent(UiInteractiveText);
    fixture.componentRef.setInput('text', 'Madrid es una ciudad increíble.');
    fixture.componentRef.setInput('targetLanguage', 'es');
    fixture.componentRef.setInput('lessonId', 'lesson-42');
    fixture.detectChanges();

    const wordButtons = Array.from(
      fixture.nativeElement.querySelectorAll('[role="button"][lang="es"]'),
    ) as HTMLElement[];
    const ciudadBtn = wordButtons.find((b) => b.textContent?.trim() === 'ciudad');
    expect(ciudadBtn).toBeTruthy();

    const ctxEvent = new MouseEvent('contextmenu', {
      bubbles: true,
      cancelable: true,
      clientX: 140,
      clientY: 220,
    });
    ciudadBtn!.dispatchEvent(ctxEvent);

    expect(ctxEvent.defaultPrevented).toBe(true);
    expect(menuService.state()).toEqual({
      word: 'ciudad',
      targetLanguage: 'es',
      contextSentence: 'Madrid es una ciudad increíble.',
      lessonId: 'lesson-42',
      x: 140,
      y: 220,
    });
  });

  it('recognizes Spanish phrases vs Ukrainian prose and preserves multi-word phrase punctuation', () => {
    const service = new WordContextMenuService();

    expect(service.isTargetLanguageText('¿Cómo está usted?', 'es')).toBe(true);
    expect(service.isTargetLanguageText('Que tengas un buen día', 'es')).toBe(true);
    expect(service.isTargetLanguageText('Обидві колонки передають ту саму думку.', 'es')).toBe(false);
    expect(service.cleanWord('  ¿Cómo está usted?  ')).toBe('¿Cómo está usted?');
    expect(service.cleanWord('«hablo»,')).toBe('hablo');
  });
});
