import { Component, computed, inject, input, signal } from '@angular/core';
import { SessionStore } from '../../../core/session/session.store';
import { LexemeLookupDto, WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { UiWordPopover } from './ui-word-popover';

interface TextToken {
  readonly id: number;
  readonly raw: string;
  readonly isWord: boolean;
}

const WORD_SPLIT_REGEX = /([\p{L}\p{M}]+(?:['’\-][\p{L}\p{M}]+)*)/gu;

@Component({
  selector: 'll-interactive-text',
  host: { class: 'inline-block relative' },
  imports: [UiWordPopover],
  template: `
    @if (canTapTranslate()) {
      <span [attr.lang]="targetLanguage()" class="inline">
        @for (token of tokens(); track token.id) {
          @if (token.isWord) {
            <button
              type="button"
              (click)="onTokenClick(token, $event)"
              [attr.aria-expanded]="activeTokenId() === token.id"
              [attr.lang]="targetLanguage()"
              class="inline rounded px-0.5 -mx-0.5 underline decoration-dotted decoration-[var(--color-primary)]/45 underline-offset-4 hover:bg-[var(--color-primary-soft)] hover:text-[var(--color-primary-on-soft)] focus-visible:outline-2 focus-visible:outline-[var(--color-primary)] transition-colors cursor-pointer font-inherit text-inherit"
              [class.bg-[var(--color-primary-soft)]]="activeTokenId() === token.id"
              [class.text-[var(--color-primary-on-soft)]]="activeTokenId() === token.id"
            >{{ token.raw }}</button>
          } @else {
            <span>{{ token.raw }}</span>
          }
        }
      </span>

      @if (activeWord(); as term) {
        <div class="absolute left-0 top-full z-40">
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
      <span [attr.lang]="targetLanguage()" class="inline">{{ text() }}</span>
    }
  `,
})
export class UiInteractiveText {
  private readonly lookupService = inject(WordLookupService);
  private readonly sessionStore = inject(SessionStore);

  readonly text = input.required<string>();
  readonly targetLanguage = input('es');
  readonly lessonId = input<string | null>(null);

  protected readonly canTapTranslate = computed(
    () => !this.sessionStore.isAuthenticated() || this.sessionStore.hasTapTranslate(),
  );

  protected readonly activeTokenId = signal<number | null>(null);
  protected readonly activeWord = signal<string | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly lookupError = signal(false);
  protected readonly lookupResult = signal<LexemeLookupDto | null>(null);
  private lastTriggerEl: HTMLButtonElement | null = null;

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

  protected async onTokenClick(token: TextToken, event: MouseEvent): Promise<void> {
    event.stopPropagation();
    const trigger = event.currentTarget as HTMLButtonElement | null;

    if (this.activeTokenId() === token.id) {
      this.closePopover();
      return;
    }

    this.lastTriggerEl = trigger;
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
}
