import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef, Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { TargetText } from '../target-text/target-text';
import { CharPaletteInput } from './char-palette-input';

@Component({
  imports: [CharPaletteInput, TargetText],
  template: `
    <ll-target-text [targetLanguage]="lang()">Hola España</ll-target-text>
    <ll-char-palette-input
      inputId="practice"
      label="Answer"
      [targetLanguage]="lang()"
      [(value)]="answer"
    />
  `,
})
class PaletteHost {
  readonly lang = signal('es');
  readonly answer = signal('espaa');
}

describe('TargetText & CharPaletteInput (#105)', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [PaletteHost],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    TestBed.inject(LanguageRegistryStore);
    TestBed.tick();
    TestBed.inject(HttpTestingController).expectOne('/api/languages/options').flush({
      goals: ['travel'], interests: ['daily-life'],
      tutorModes: ['grammar'], writingTypes: ['email'], exerciseTypes: ['Mixed'],
      exerciseMinCount: 1, exerciseMaxCount: 4, defaultExerciseCount: 3,
      levels: ['A1'], levelScale: 'CEFR', defaultAiLevel: 'A1', programs: [], dailyMinutes: [15], defaultDailyMinutes: 15,
      instructionLocales: ['uk', 'en'], languages: [
      {
        code: 'es',
        defaultVariant: 'es-ES',
        nativeName: 'Español',
        displayNames: { uk: 'Іспанська', en: 'Spanish' },
        isEnabled: true,
        levelScale: 'CEFR',
        writingDirection: 'ltr',
        accentColor: '#F5A623',
        specialChars: ['ñ', 'á', 'é', 'í', 'ó', 'ú', 'ü', '¿', '¡'],
        ttsVoice: 'es-ES-ElviraNeural',
        sttLocale: 'es-ES',
        normalizationProfile: 'es-default',
      },
      {
        code: 'de',
        defaultVariant: 'de-DE',
        nativeName: 'Deutsch',
        displayNames: { uk: 'Німецька', en: 'German' },
        isEnabled: true,
        levelScale: 'CEFR',
        writingDirection: 'ltr',
        accentColor: '#2563EB',
        specialChars: ['ä', 'ö', 'ü', 'ß'],
        ttsVoice: 'de-DE-KatjaNeural',
        sttLocale: 'de-DE',
        normalizationProfile: 'de-default',
      },
    ] });
    await TestBed.inject(ApplicationRef).whenStable();
  });

  it('sets lang/dir on target text and inserts special character at caret without losing position', () => {
    const fixture = TestBed.createComponent(PaletteHost);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    const span = el.querySelector('ll-target-text span');
    expect(span?.getAttribute('lang')).toBe('es');
    expect(span?.getAttribute('dir')).toBe('ltr');

    const input = el.querySelector<HTMLInputElement>('#practice')!;
    expect(input.getAttribute('lang')).toBe('es');
    expect(input.getAttribute('spellcheck')).toBe('false');

    input.focus();
    input.setSelectionRange(4, 4);

    const enyeBtn = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'ñ')!;
    enyeBtn.click();
    fixture.detectChanges();

    expect(fixture.componentInstance.answer()).toBe('españa');
    expect(input.selectionStart).toBe(5);
  });

  it('moves a single tab stop through the configured palette and resets it on language change', () => {
    const fixture = TestBed.createComponent(PaletteHost);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    const active = () => el.querySelector<HTMLButtonElement>('[role="toolbar"] button[tabindex="0"]')!;
    const press = (key: string, character: string) => {
      active().dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
      fixture.detectChanges();
      expect(el.querySelectorAll('button[tabindex="0"]')).toHaveLength(1);
      expect(active().textContent?.trim()).toBe(character);
      expect(document.activeElement).toBe(active());
    };
    press('End', '¡');
    press('ArrowRight', 'ñ');
    press('ArrowLeft', '¡');
    press('Home', 'ñ');
    press('ArrowRight', 'á');
    fixture.componentInstance.lang.set('de');
    fixture.detectChanges();
    expect(active().textContent?.trim()).toBe('ä');
  });

  it('switches palette characters when targetLanguage changes', () => {
    const fixture = TestBed.createComponent(PaletteHost);
    fixture.componentInstance.lang.set('de');
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    const buttons = Array.from(el.querySelectorAll('button')).map((b) => b.textContent?.trim());
    expect(buttons).toEqual(['ä', 'ö', 'ü', 'ß']);
  });
});
