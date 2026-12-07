import { Service, signal } from '@angular/core';

export interface WordContextMenuState {
  readonly word: string;
  readonly targetLanguage: string;
  readonly contextSentence: string;
  readonly lessonId: string | null;
  readonly x: number;
  readonly y: number;
}

export interface ExtractedSelection {
  readonly text: string;
  readonly contextSentence: string;
  readonly x: number;
  readonly y: number;
}

const TRIM_SINGLE_WORD_PUNCT_REGEX = /^[\s¡¿.,!?;:«»"'()[\]{}—–-]+|[\s¡¿.,!?;:«»"'()[\]{}—–-]+$/g;
const TRIM_PHRASE_EDGE_REGEX = /^[\s«»"'()[\]{}—–-]+|[\s«»"'()[\]{}—–,;:-]+$/g;
const WORD_CHAR_REGEX = /[\p{L}\p{M}'’-]/u;
const LATIN_LETTER_REGEX = /[A-Za-zÀ-ÖØ-öø-ÿĀ-žÑñ]/g;
const CYRILLIC_LETTER_REGEX = /[А-Яа-яЁёІіЇїЄєҐґ]/g;

const MAX_SELECTION_CHARS = 160;
const MAX_SELECTION_WORDS = 25;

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

interface CaretPositionLike {
  readonly offsetNode: Node | null;
  readonly offset: number;
}

interface CaretApis {
  caretPositionFromPoint?: (x: number, y: number) => CaretPositionLike | null;
  caretRangeFromPoint?: (x: number, y: number) => Range | null;
}

@Service()
export class WordContextMenuService {
  readonly state = signal<WordContextMenuState | null>(null);

  open(next: WordContextMenuState): void {
    const cleaned = this.cleanWord(next.word);
    if (!cleaned) {
      return;
    }
    this.state.set({
      ...next,
      word: cleaned,
    });
  }

  close(): void {
    this.state.set(null);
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
      return latinCount > 0 && latinCount >= cyrillicCount;
    }

    if (CYRILLIC_SCRIPT_LANGUAGES.has(baseLang)) {
      return cyrillicCount > 0 && cyrillicCount >= latinCount;
    }

    // For non-Latin/non-Cyrillic target scripts (e.g. ja, ko, zh, ar), avoid triggering on pure Cyrillic UI text
    return cyrillicCount === 0;
  }

  extractSelectionFromDocument(doc: Document, activeLang: string): ExtractedSelection | null {
    const selection = doc.defaultView?.getSelection();
    if (!selection || selection.isCollapsed || selection.rangeCount === 0) {
      return null;
    }

    const rawText = selection.toString();
    const cleaned = this.cleanWord(rawText);
    if (
      !cleaned ||
      cleaned.length > MAX_SELECTION_CHARS ||
      cleaned.split(/\s+/).length > MAX_SELECTION_WORDS
    ) {
      return null;
    }

    const range = selection.getRangeAt(0);
    const commonNode = range.commonAncestorContainer;
    const commonEl =
      commonNode.nodeType === Node.ELEMENT_NODE
        ? (commonNode as HTMLElement)
        : commonNode.parentElement;

    if (!commonEl) {
      return null;
    }

    if (
      commonEl.closest(
        'input, textarea, select, [contenteditable="true"], ll-word-context-menu, ll-word-popover, [role="dialog"], nav, header',
      )
    ) {
      return null;
    }

    const normalizedActive = activeLang.trim().toLowerCase();
    const langHost = commonEl.closest<HTMLElement>('[lang]');
    const langCode = langHost?.getAttribute('lang')?.trim().toLowerCase() ?? '';
    const insideTargetLang =
      Boolean(langHost) &&
      (langCode === normalizedActive || langCode.startsWith(`${normalizedActive}-`));

    if (!insideTargetLang && !this.isTargetLanguageText(cleaned, normalizedActive)) {
      return null;
    }

    const rect = range.getBoundingClientRect();
    if (!rect || (rect.width === 0 && rect.height === 0)) {
      return null;
    }

    const contextHost = langHost ?? commonEl.closest<HTMLElement>('p, td, li, div, article') ?? commonEl;
    const contextSentence = (contextHost.textContent ?? cleaned).replace(/\s+/g, ' ').trim().slice(0, 240);

    return {
      text: cleaned,
      contextSentence,
      x: rect.left,
      y: rect.bottom + 8,
    };
  }

  extractWordFromEvent(event: MouseEvent, doc: Document): string | null {
    const target = event.target as HTMLElement | null;
    if (!target) return null;

    // 1. Active user selection (word, phrase, or full sentence up to 160 chars) takes priority
    const selection = doc.defaultView?.getSelection()?.toString().trim() ?? '';
    if (
      selection.length > 0 &&
      selection.length <= MAX_SELECTION_CHARS &&
      selection.split(/\s+/).length <= MAX_SELECTION_WORDS
    ) {
      const cleanedSelection = this.cleanWord(selection);
      if (cleanedSelection) {
        return cleanedSelection;
      }
    }

    // 2. Explicit word token attribute (e.g., UiInteractiveText spans)
    const explicit = target.closest<HTMLElement>('[data-word]')?.getAttribute('data-word');
    if (explicit) {
      return this.cleanWord(explicit) || null;
    }

    // 3. Word directly under mouse cursor via caret API
    const fromCaret = this.extractWordAtPoint(doc as unknown as CaretApis, event.clientX, event.clientY);
    if (fromCaret) {
      return fromCaret;
    }

    // 4. Fallback when right-clicking a short single-word/phrase target-lang badge/button/cell
    const text = this.cleanWord(target.textContent ?? '');
    if (text.length > 0 && text.length <= 80 && text.split(/\s+/).length <= 8) {
      return text;
    }

    return null;
  }

  private extractWordAtPoint(doc: CaretApis, x: number, y: number): string | null {
    let textNode: Node | null = null;
    let offset = 0;

    if (typeof doc.caretPositionFromPoint === 'function') {
      const pos = doc.caretPositionFromPoint(x, y);
      if (pos) {
        textNode = pos.offsetNode;
        offset = pos.offset;
      }
    } else if (typeof doc.caretRangeFromPoint === 'function') {
      const range = doc.caretRangeFromPoint(x, y);
      if (range) {
        textNode = range.startContainer;
        offset = range.startOffset;
      }
    }

    if (!textNode || textNode.nodeType !== Node.TEXT_NODE) {
      return null;
    }

    const content = textNode.textContent ?? '';
    if (!content) return null;

    let start = Math.min(offset, content.length);
    let end = start;

    // If caret landed just after the last letter of a word, step back one char
    if (start > 0 && (start >= content.length || !WORD_CHAR_REGEX.test(content[start]))) {
      if (WORD_CHAR_REGEX.test(content[start - 1])) {
        start -= 1;
        end = start;
      }
    }

    if (start >= content.length || !WORD_CHAR_REGEX.test(content[start])) {
      return null;
    }

    while (start > 0 && WORD_CHAR_REGEX.test(content[start - 1])) {
      start--;
    }
    while (end < content.length && WORD_CHAR_REGEX.test(content[end])) {
      end++;
    }

    const candidate = this.cleanWord(content.slice(start, end));
    return candidate.length > 0 ? candidate : null;
  }
}
