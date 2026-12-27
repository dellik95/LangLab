import { DOCUMENT } from '@angular/common';
import {
  Component,
  ElementRef,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { sanitizeRichTextHtml } from './rich-text.utils';

export type RichFormatAction = 'bold' | 'italic' | 'underline' | 'mark' | 'code' | 'ul' | 'ol' | 'clear';

@Component({
  selector: 'll-rich-text-editor',
  host: { class: 'block min-w-0 flex-1' },
  template: `
    <div
      class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] overflow-hidden transition-colors focus-within:border-[var(--color-primary)] focus-within:ring-2 focus-within:ring-[var(--color-primary)]/15"
    >
      <div
        role="toolbar"
        [attr.aria-label]="ariaLabel()"
        class="flex flex-wrap items-center gap-1 border-b border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2 py-1.5"
      >
        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('bold')"
          title="Bold (Ctrl+B)"
          aria-label="Bold"
          class="inline-flex h-7 min-w-7 items-center justify-center rounded-lg border border-transparent px-1.5 text-xs font-extrabold text-[var(--color-text-primary)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] cursor-pointer"
        >
          B
        </button>
        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('italic')"
          title="Italic (Ctrl+I)"
          aria-label="Italic"
          class="inline-flex h-7 min-w-7 items-center justify-center rounded-lg border border-transparent px-1.5 text-xs italic font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] cursor-pointer"
        >
          I
        </button>
        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('underline')"
          title="Underline (Ctrl+U)"
          aria-label="Underline"
          class="inline-flex h-7 min-w-7 items-center justify-center rounded-lg border border-transparent px-1.5 text-xs underline font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] cursor-pointer"
        >
          U
        </button>

        <span class="mx-0.5 h-4 w-px bg-[var(--color-border)]" aria-hidden="true"></span>

        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('mark')"
          title="Highlight rule / exception"
          aria-label="Highlight"
          class="inline-flex h-7 items-center justify-center rounded-lg border border-transparent px-2 text-[11px] font-bold bg-[var(--color-warning-soft)] text-[var(--color-accent-warm-text)] hover:border-[var(--color-warning)]/40 cursor-pointer"
        >
          HL
        </button>
        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('code')"
          title="Target language chip / ending"
          aria-label="Code chip"
          class="inline-flex h-7 items-center justify-center rounded-lg border border-[var(--color-primary)]/25 bg-[var(--color-surface-card)] px-2 text-[11px] font-bold text-[var(--color-primary-on-soft)] hover:border-[var(--color-primary)] cursor-pointer"
        >
          ES
        </button>

        <span class="mx-0.5 h-4 w-px bg-[var(--color-border)]" aria-hidden="true"></span>

        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('ul')"
          title="Bullet list"
          aria-label="Bullet list"
          class="inline-flex h-7 min-w-7 items-center justify-center rounded-lg border border-transparent px-1.5 text-xs font-bold text-[var(--color-text-secondary)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] hover:text-[var(--color-text-primary)] cursor-pointer"
        >
          •≡
        </button>
        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('ol')"
          title="Numbered list"
          aria-label="Numbered list"
          class="inline-flex h-7 min-w-7 items-center justify-center rounded-lg border border-transparent px-1.5 text-xs font-bold text-[var(--color-text-secondary)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] hover:text-[var(--color-text-primary)] cursor-pointer"
        >
          1.
        </button>

        <span class="mx-0.5 h-4 w-px bg-[var(--color-border)]" aria-hidden="true"></span>

        <button
          type="button"
          (mousedown)="preventSelectionLoss($event)"
          (click)="apply('clear')"
          title="Clear formatting"
          aria-label="Clear formatting"
          class="inline-flex h-7 items-center justify-center rounded-lg border border-transparent px-2 text-[11px] font-semibold text-[var(--color-text-muted)] hover:border-[var(--color-border)] hover:bg-[var(--color-surface-card)] hover:text-[var(--color-text-primary)] cursor-pointer"
        >
          Tx
        </button>
      </div>

      <div
        #surface
        contenteditable="true"
        role="textbox"
        aria-multiline="true"
        [attr.aria-label]="ariaLabel()"
        [attr.data-placeholder]="placeholder()"
        (input)="onInput()"
        (blur)="onBlur()"
        (paste)="onPaste($event)"
        (keydown)="onKeydown($event)"
        class="ll-rich-text ll-rich-editor-surface w-full px-3 py-2 text-sm text-[var(--color-text-primary)] focus:outline-none"
        [class.min-h-14]="compact()"
        [class.min-h-24]="!compact()"
      ></div>
    </div>
  `,
})
export class UiRichTextEditor {
  private readonly doc = inject(DOCUMENT);
  private readonly surface = viewChild<ElementRef<HTMLDivElement>>('surface');

  readonly value = input<string>('');
  readonly placeholder = input<string>('');
  readonly ariaLabel = input<string>('Rich text editor');
  readonly compact = input<boolean>(false);

  readonly valueChange = output<string>();
  readonly imagePasted = output<File>();

  private readonly lastEmitted = signal<string | null>(null);

  constructor() {
    effect(() => {
      const incoming = sanitizeRichTextHtml(this.value());
      const el = this.surface()?.nativeElement;
      if (!el) return;
      if (incoming === this.lastEmitted()) return;
      if (sanitizeRichTextHtml(el.innerHTML) !== incoming) {
        el.innerHTML = incoming;
      }
      this.lastEmitted.set(incoming);
    });
  }

  protected preventSelectionLoss(event: MouseEvent): void {
    event.preventDefault();
  }

  protected apply(action: RichFormatAction): void {
    const el = this.surface()?.nativeElement;
    if (!el) return;
    el.focus();

    switch (action) {
      case 'bold':
        this.doc.execCommand('bold');
        break;
      case 'italic':
        this.doc.execCommand('italic');
        break;
      case 'underline':
        this.doc.execCommand('underline');
        break;
      case 'ul':
        this.doc.execCommand('insertUnorderedList');
        break;
      case 'ol':
        this.doc.execCommand('insertOrderedList');
        break;
      case 'mark':
        this.toggleInlineTag(el, 'mark');
        break;
      case 'code':
        this.toggleInlineTag(el, 'code');
        break;
      case 'clear':
        this.clearSelectionFormatting(el);
        break;
    }

    this.emitCleanHtml();
  }

  protected onInput(): void {
    this.emitCleanHtml();
  }

  protected onBlur(): void {
    const el = this.surface()?.nativeElement;
    if (!el) return;
    const clean = sanitizeRichTextHtml(el.innerHTML);
    if (el.innerHTML !== clean) {
      el.innerHTML = clean;
    }
    this.emitValue(clean);
  }

  protected onPaste(event: ClipboardEvent): void {
    const items = event.clipboardData?.items;
    if (items) {
      for (let i = 0; i < items.length; i++) {
        const item = items[i];
        if (item.kind === 'file' && item.type.startsWith('image/')) {
          const file = item.getAsFile();
          if (file) {
            event.preventDefault();
            this.imagePasted.emit(file);
            return;
          }
        }
      }
    }

    event.preventDefault();
    const html = event.clipboardData?.getData('text/html');
    const plain = event.clipboardData?.getData('text/plain') ?? '';
    const sanitized = sanitizeRichTextHtml(html && html.trim().length > 0 ? html : plain);
    if (sanitized) {
      this.doc.execCommand('insertHTML', false, sanitized);
      this.emitCleanHtml();
    }
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (!(event.ctrlKey || event.metaKey)) return;
    const key = event.key.toLowerCase();
    if (key === 'b') {
      event.preventDefault();
      this.apply('bold');
    } else if (key === 'i') {
      event.preventDefault();
      this.apply('italic');
    } else if (key === 'u') {
      event.preventDefault();
      this.apply('underline');
    }
  }

  private toggleInlineTag(root: HTMLElement, tagName: 'mark' | 'code'): void {
    const selection = this.doc.getSelection();
    if (!selection || selection.rangeCount === 0) return;
    const range = selection.getRangeAt(0);
    if (!root.contains(range.commonAncestorContainer)) return;

    const existing = this.findAncestorTag(range.commonAncestorContainer, root, tagName);
    if (existing) {
      const parent = existing.parentNode;
      if (!parent) return;
      while (existing.firstChild) {
        parent.insertBefore(existing.firstChild, existing);
      }
      parent.removeChild(existing);
      return;
    }

    if (range.collapsed) return;
    const wrapper = this.doc.createElement(tagName);
    const fragment = range.extractContents();
    wrapper.appendChild(fragment);
    range.insertNode(wrapper);
    selection.removeAllRanges();
    const next = this.doc.createRange();
    next.selectNodeContents(wrapper);
    selection.addRange(next);
  }

  private clearSelectionFormatting(root: HTMLElement): void {
    const selection = this.doc.getSelection();
    if (!selection || selection.rangeCount === 0) return;
    const range = selection.getRangeAt(0);
    if (!root.contains(range.commonAncestorContainer)) return;
    if (range.collapsed) {
      root.textContent = root.textContent ?? '';
      return;
    }
    const plain = range.toString();
    range.deleteContents();
    range.insertNode(this.doc.createTextNode(plain));
  }

  private findAncestorTag(node: Node, root: HTMLElement, tagName: string): HTMLElement | null {
    let cur: Node | null = node;
    while (cur && cur !== root) {
      if (cur.nodeType === 1 && (cur as HTMLElement).tagName.toLowerCase() === tagName) {
        return cur as HTMLElement;
      }
      cur = cur.parentNode;
    }
    return null;
  }

  private emitCleanHtml(): void {
    const el = this.surface()?.nativeElement;
    if (!el) return;
    const clean = sanitizeRichTextHtml(el.innerHTML);
    this.emitValue(clean);
  }

  private emitValue(clean: string): void {
    if (clean === this.lastEmitted()) return;
    this.lastEmitted.set(clean);
    this.valueChange.emit(clean);
  }
}
