import { Component, computed, inject, input } from '@angular/core';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';

const WORDS = /([\p{L}\p{M}]+(?:['’\-][\p{L}\p{M}]+)*)/gu;

@Component({
  selector: 'll-interactive-text',
  host: { class: 'inline select-text' },
  template: `
    @for (token of tokens(); track $index) {
      @if (token.isWord) {
        <span role="button" tabindex="0" aria-haspopup="menu"
          [attr.data-word]="token.raw" [attr.lang]="targetLanguage()"
          (contextmenu)="open(token.raw, $event)"
          (keydown.enter)="open(token.raw, $event)"
          (keydown.space)="open(token.raw, $event)"
          class="underline decoration-dotted decoration-[var(--color-primary)]/45 underline-offset-4 focus-visible:ring-2 cursor-context-menu"
        >{{ token.raw }}</span>
      } @else {
        <span>{{ token.raw }}</span>
      }
    }
  `,
})
export class UiInteractiveText {
  private readonly menu = inject(WordContextMenuService);
  readonly text = input.required<string>();
  readonly targetLanguage = input('es');
  readonly lessonId = input<string | null>(null);

  protected readonly tokens = computed(() => this.text().split(WORDS).map((raw, index) => ({
    raw,
    isWord: index % 2 === 1 && this.menu.isTargetLanguageText(raw, this.targetLanguage()),
  })));

  protected open(word: string, event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    const element = event.currentTarget as HTMLElement;
    const rect = element.getBoundingClientRect();
    const selection = element.ownerDocument.getSelection();
    const phrase = selection?.toString().trim() ?? '';
    const host = element.closest('ll-interactive-text');
    const sameText = host?.contains(selection?.anchorNode ?? null) && host.contains(selection?.focusNode ?? null);
    this.menu.open({
      word: sameText && selection?.containsNode(element, true) && phrase.length <= 160
        && this.menu.isTargetLanguageText(phrase, this.targetLanguage()) ? phrase : word,
      targetLanguage: this.targetLanguage(),
      contextSentence: this.text(),
      lessonId: this.lessonId(),
      x: event instanceof MouseEvent ? event.clientX : rect.left,
      y: event instanceof MouseEvent ? event.clientY : rect.bottom,
    });
  }
}
