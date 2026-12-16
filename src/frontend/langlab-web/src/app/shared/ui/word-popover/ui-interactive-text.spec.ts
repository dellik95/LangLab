import { TestBed } from '@angular/core/testing';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';
import { UiInteractiveText } from './ui-interactive-text';

describe('UiInteractiveText', () => {
  it('leaves Ukrainian text plain and does not open a menu on left click', () => {
    const fixture = TestBed.createComponent(UiInteractiveText);
    fixture.componentRef.setInput('text', 'perro — собака');
    fixture.detectChanges();
    const words = fixture.nativeElement.querySelectorAll('[data-word]');
    expect(words.length).toBe(1);
    expect(words[0].textContent).toBe('perro');
    words[0].click();
    expect(TestBed.inject(WordContextMenuService).state()).toBeNull();
    expect(fixture.nativeElement.querySelector('[role="dialog"]')).toBeNull();
  });

  it('opens word context menu on right-click with exact token and sentence context', () => {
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
    const service = TestBed.inject(WordContextMenuService);

    expect(service.isTargetLanguageText('¿Cómo está usted?', 'es')).toBe(true);
    expect(service.isTargetLanguageText('Que tengas un buen día', 'es')).toBe(true);
    expect(service.isTargetLanguageText('Обидві колонки передають ту саму думку.', 'es')).toBe(false);
    expect(service.cleanWord('  ¿Cómo está usted?  ')).toBe('¿Cómo está usted?');
    expect(service.cleanWord('«hablo»,')).toBe('hablo');
  });
});
