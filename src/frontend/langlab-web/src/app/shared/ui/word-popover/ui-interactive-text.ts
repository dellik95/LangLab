import { DOCUMENT } from '@angular/common';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { SessionStore } from '../../../core/session/session.store';
import { LexemeLookupDto, WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { WordContextMenuService } from '../word-context-menu/word-context-menu.service';
import { UiWordPopover } from './ui-word-popover';

interface TextToken {
  readonly id: number;
  readonly raw: string;
  readonly isWord: boolean;
}

interface PopoverAnchor {
  readonly left: number;
  readonly top: number;
}

const WORD_SPLIT_REGEX = /([\p{L}\p{M}]+(?:['’\-][\p{L}\p{M}]+)*)/gu;
const POPOVER_WIDTH_PX = 312;
const POPOVER_ESTIMATED_HEIGHT_PX = 235;
const VIEWPORT_PADDING_PX = 12;

@Component({
  selector: 'll-interactive-text',
  host: {
    class: 'inline-block relative select-text',
    '(window:scroll)': 'onWindowScroll()',
    '(window:resize)': 'onWindowScroll()',
  },
  imports: [UiWordPopover],
  template: `
    @if (canTapTranslate()) {
      <span [attr.lang]="targetLanguage()" class="inline select-text">
        @for (token of tokens(); track token.id) {
          @if (token.isWord) {
            <span
              role="button"
              tabindex="0"
              (click)="onTokenClick(token, $event)"
              (keydown.enter)="onTokenClick(token, $event)"
              (keydown.space)="$event.preventDefault(); onTokenClick(token, $event)"
              (contextmenu)="onTokenContextMenu(token, $event)"
              [attr.data-word]="token.raw"
              [attr.aria-expanded]="activeTokenId() === token.id"
              [attr.lang]="targetLanguage()"
              class="inline select-text rounded-md px-0.5 -mx-0.5 underline decoration-dotted decoration-[var(--color-primary)]/45 underline-offset-4 hover:bg-[var(--color-primary-soft)] hover:text-[var(--color-primary-on-soft)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-primary)]/45 transition-colors cursor-pointer font-inherit text-inherit"
              [class.bg-[var(--color-primary-soft)]]="activeTokenId() === token.id"
              [class.text-[var(--color-primary-on-soft)]]="activeTokenId() === token.id"
            >{{ token.raw }}</span>
          } @else {
            <span class="select-text">{{ token.raw }}</span>
          }
        }
      </span>

      @if (activeWord(); as term) {
        <div
          class="fixed z-[60]"
          [style.left.px]="popoverPosition().left"
          [style.top.px]="popoverPosition().top"
        >
          <ll-word-popover
            [term]="term"
            [targetLanguage]="targetLanguage()"
            [loading]="loading()"
            [saving]="saving()"
            [error]="lookupError()"
            [result]="lookupResult()"
            (saveRequested)="onSaveWord($event)"
            (closed)="closePopover()"
          />
        </div>
      }
    } @else {
      <span [attr.lang]="targetLanguage()" class="inline select-text">{{ text() }}</span>
    }
  `,
})
export class UiInteractiveText {
  private readonly document = inject(DOCUMENT);
  private readonly lookupService = inject(WordLookupService);
  private readonly sessionStore = inject(SessionStore);
  private readonly contextMenu = inject(WordContextMenuService);

  readonly text = input.required<string>();
  readonly targetLanguage = input('es');
  readonly lessonId = input<string | null>(null);

  protected readonly canTapTranslate = computed(
    () => !this.sessionStore.isAuthenticated() || this.sessionStore.hasTapTranslate(),
  );

  protected readonly activeTokenId = signal<number | null>(null);
  protected readonly activeWord = signal<string | null>(null);
  protected readonly popoverPosition = signal<PopoverAnchor>({ left: VIEWPORT_PADDING_PX, top: VIEWPORT_PADDING_PX });
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly lookupError = signal(false);
  protected readonly lookupResult = signal<LexemeLookupDto | null>(null);
  private lastTriggerEl: HTMLElement | null = null;

  constructor() {
    effect(() => {
      if (this.contextMenu.state() !== null && this.activeWord() !== null) {
        this.activeTokenId.set(null);
        this.activeWord.set(null);
        this.lookupResult.set(null);
        this.lastTriggerEl = null;
      }
    });
  }

  protected readonly tokens = computed<readonly TextToken[]>(() => {
    const rawText = this.text() ?? '';
    if (!rawText) return [];
    const parts = rawText.split(WORD_SPLIT_REGEX);
    return parts
      .filter((part) => part.length > 0)
      .map((raw, idx) => ({
        id: idx,
        raw,
        isWord: /^[\p{L}\p{M}]/u.test(raw),
      }));
  });

  protected async onTokenClick(token: TextToken, event: Event): Promise<void> {
    // If the user just dragged to select a phrase/sentence, let the selection menu handle it instead of opening single-word popover
    if (event instanceof MouseEvent) {
      const selected = this.document.defaultView?.getSelection()?.toString().trim() ?? '';
      if (selected.length > 0) {
        return;
      }
    }

    event.stopPropagation();
    this.contextMenu.close();
    const trigger = event.currentTarget as HTMLElement | null;

    if (this.activeTokenId() === token.id) {
      this.closePopover();
      return;
    }

    this.lastTriggerEl = trigger;
    this.popoverPosition.set(this.computePopoverPosition(trigger));
    this.activeTokenId.set(token.id);
    this.activeWord.set(token.raw);
    this.loading.set(true);
    this.lookupError.set(false);
    this.lookupResult.set(null);

    try {
      const dto = await this.lookupService.lookup(
        token.raw,
        this.targetLanguage(),
        this.text(),
        this.lessonId(),
      );
      if (this.activeTokenId() === token.id) {
        this.lookupResult.set(dto);
      }
    } catch {
      if (this.activeTokenId() === token.id) {
        this.lookupError.set(true);
      }
    } finally {
      if (this.activeTokenId() === token.id) {
        this.loading.set(false);
      }
    }
  }

  protected onTokenContextMenu(token: TextToken, event: MouseEvent): void {
    event.preventDefault();
    event.stopPropagation();
    this.closePopover();
    const selected = this.document.defaultView?.getSelection()?.toString().trim() ?? '';
    const wordOrPhrase =
      selected.length > 0 && selected.length <= 160 ? selected : token.raw;
    this.contextMenu.open({
      word: wordOrPhrase,
      targetLanguage: this.targetLanguage(),
      contextSentence: this.text(),
      lessonId: this.lessonId(),
      x: event.clientX,
      y: event.clientY,
    });
  }

  protected async onSaveWord(dto: LexemeLookupDto): Promise<void> {
    if (this.saving() || dto.savedUserWordId) return;
    this.saving.set(true);
    try {
      const updated = await this.lookupService.saveToDictionary(dto, this.text());
      this.lookupResult.set(updated);
    } catch {
      this.lookupError.set(true);
    } finally {
      this.saving.set(false);
    }
  }

  protected onWindowScroll(): void {
    if (this.activeWord() !== null) {
      this.activeTokenId.set(null);
      this.activeWord.set(null);
      this.lookupResult.set(null);
      this.lastTriggerEl = null;
    }
  }

  protected closePopover(): void {
    const trigger = this.lastTriggerEl;
    this.activeTokenId.set(null);
    this.activeWord.set(null);
    this.lookupResult.set(null);
    this.lastTriggerEl = null;
    if (trigger) {
      queueMicrotask(() => trigger.focus());
    }
  }

  private computePopoverPosition(trigger: HTMLElement | null): PopoverAnchor {
    const win = this.document.defaultView;
    const vw = win?.innerWidth ?? 1280;
    const vh = win?.innerHeight ?? 800;
    const rect = trigger?.getBoundingClientRect();
    if (!rect) {
      return { left: VIEWPORT_PADDING_PX, top: VIEWPORT_PADDING_PX };
    }

    const width = Math.min(POPOVER_WIDTH_PX, vw - VIEWPORT_PADDING_PX * 2);
    const left = Math.max(
      VIEWPORT_PADDING_PX,
      Math.min(rect.left, vw - width - VIEWPORT_PADDING_PX),
    );

    const belowTop = rect.bottom + 8;
    const fitsBelow = belowTop + POPOVER_ESTIMATED_HEIGHT_PX <= vh - VIEWPORT_PADDING_PX;
    const aboveTop = Math.max(VIEWPORT_PADDING_PX, rect.top - POPOVER_ESTIMATED_HEIGHT_PX - 8);
    const top = fitsBelow
      ? belowTop
      : Math.max(VIEWPORT_PADDING_PX, Math.min(aboveTop, vh - POPOVER_ESTIMATED_HEIGHT_PX - VIEWPORT_PADDING_PX));

    return { left, top };
  }
}
