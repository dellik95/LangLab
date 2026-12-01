import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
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

    const store = TestBed.inject(LanguageRegistryStore);
    store.setLanguagesForTesting([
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
    ]);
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

  it('switches palette characters when targetLanguage changes', () => {
    const fixture = TestBed.createComponent(PaletteHost);
    fixture.componentInstance.lang.set('de');
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    const buttons = Array.from(el.querySelectorAll('button')).map((b) => b.textContent?.trim());
    expect(buttons).toEqual(['ä', 'ö', 'ü', 'ß']);
  });
});
