import { Service, signal } from '@angular/core';

export interface WordContextMenuState {
  readonly word: string;
  readonly targetLanguage: string;
  readonly contextSentence: string;
  readonly lessonId: string | null;
  readonly x: number;
  readonly y: number;
}

const TRIM_PUNCT_REGEX = /^[\s¡¿.,!?;:«»"'()[\]{}—–-]+|[\s¡¿.,!?;:«»"'()[\]{}—–-]+$/g;
const WORD_CHAR_REGEX = /[\p{L}\p{M}'’-]/u;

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
    return raw.trim().replace(TRIM_PUNCT_REGEX, '').trim();
  }

  extractWordFromEvent(event: MouseEvent, doc: Document): string | null {
    const target = event.target as HTMLElement | null;
    if (!target) return null;

    // 1. Explicit word token attribute (e.g., UiInteractiveText buttons)
    const explicit = target.closest<HTMLElement>('[data-word]')?.getAttribute('data-word');
    if (explicit) {
      return this.cleanWord(explicit) || null;
    }

    // 2. Short active selection (1-4 words)
    const selection = doc.defaultView?.getSelection()?.toString().trim() ?? '';
    if (selection.length > 0 && selection.length <= 64 && selection.split(/\s+/).length <= 4) {
      const cleanedSelection = this.cleanWord(selection);
      if (cleanedSelection) {
        return cleanedSelection;
      }
    }

    // 3. Word directly under mouse cursor via caret API
    const fromCaret = this.extractWordAtPoint(doc as unknown as CaretApis, event.clientX, event.clientY);
    if (fromCaret) {
      return fromCaret;
    }

    // 4. Fallback when right-clicking a short single-word/phrase target-lang badge/button
    const text = this.cleanWord(target.textContent ?? '');
    if (text.length > 0 && text.length <= 42 && text.split(/\s+/).length <= 3) {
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
