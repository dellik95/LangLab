import { inject, Service } from '@angular/core';
import { WordContextMenuState, WordMenuSelection } from './word-menu-selection';

const TRIM_SINGLE_WORD_PUNCT_REGEX = /^[\s¡¿.,!?;:«»"'()[\]{}—–-]+|[\s¡¿.,!?;:«»"'()[\]{}—–-]+$/g;
const TRIM_PHRASE_EDGE_REGEX = /^[\s«»"'()[\]{}—–-]+|[\s«»"'()[\]{}—–,;:-]+$/g;
const LATIN_LETTER_REGEX = /[A-Za-zÀ-ÖØ-öø-ÿĀ-žÑñ]/g;
const CYRILLIC_LETTER_REGEX = /[А-Яа-яЁёІіЇїЄєҐґ]/g;

const LATIN_SCRIPT_LANGUAGES = new Set([
  'es',
  'en',
  'de',
  'fr',
  'it',
  'pt',
  'pl',
  'nl',
  'sv',
  'no',
  'da',
  'cs',
  'sk',
  'ro',
  'tr',
  'vi',
  'id',
  'ca',
  'gl',
  'eu',
]);

const CYRILLIC_SCRIPT_LANGUAGES = new Set(['uk', 'bg', 'sr']);

@Service()
export class WordContextMenuService {
  private readonly selection = inject(WordMenuSelection);
  readonly state = this.selection.state;

  open(next: WordContextMenuState, origin?: Element): void {
    const cleaned = this.cleanWord(next.word);
    if (!cleaned) {
      return;
    }
    const version = Number(origin?.closest<HTMLElement>('[data-lesson-version]')?.dataset['lessonVersion']);
    this.state.set({
      ...next,
      lessonVersion: next.lessonId && Number.isSafeInteger(version) && version > 0 ? version : next.lessonVersion,
      word: cleaned,
    });
  }

  close(): void {
    this.selection.close();
  }

  cleanWord(raw: string): string {
    const collapsed = raw.replace(/\s+/g, ' ').trim();
    if (!collapsed) return '';
    if (collapsed.includes(' ')) {
      return collapsed.replace(TRIM_PHRASE_EDGE_REGEX, '').trim();
    }
    return collapsed.replace(TRIM_SINGLE_WORD_PUNCT_REGEX, '').trim();
  }

  isTargetLanguageText(raw: string, targetLanguage: string): boolean {
    const text = this.cleanWord(raw);
    if (!text || !/[\p{L}]/u.test(text)) {
      return false;
    }

    const baseLang = targetLanguage.trim().toLowerCase().split('-')[0] ?? 'es';
    const latinCount = text.match(LATIN_LETTER_REGEX)?.length ?? 0;
    const cyrillicCount = text.match(CYRILLIC_LETTER_REGEX)?.length ?? 0;

    if (LATIN_SCRIPT_LANGUAGES.has(baseLang)) {
      return latinCount > 0 && cyrillicCount === 0;
    }

    if (CYRILLIC_SCRIPT_LANGUAGES.has(baseLang)) {
      return cyrillicCount > 0 && cyrillicCount >= latinCount;
    }

    // For non-Latin/non-Cyrillic target scripts (e.g. ja, ko, zh, ar), avoid triggering on pure Cyrillic UI text
    return cyrillicCount === 0;
  }

  extractPhraseFromEvent(event: MouseEvent, targetLanguage: string): string | null {
    const target = event.target as HTMLElement | null;
    if (!target) return null;
    const host = target.closest<HTMLElement>('[lang]') ?? target;
    const phrase = this.cleanWord(host.textContent ?? '');
    if (phrase.length > 0 && phrase.length <= 160 && this.isTargetLanguageText(phrase, targetLanguage)) {
      return phrase;
    }
    return null;
  }
}
