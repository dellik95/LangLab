import { DOCUMENT } from '@angular/common';
import { Component, computed, effect, ElementRef, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../core/session/session.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { LexemeLookupDto, WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon } from '../icon/ui-icon';
import { WordContextMenuService } from './word-context-menu.service';

const MENU_WIDTH_PX = 280;
const MENU_HEIGHT_PX = 270;
const VIEWPORT_PADDING_PX = 12;

@Component({
  selector: 'll-word-context-menu',
  host: {
    '(document:keydown.escape)': 'onEscape()',
    '(document:mousedown)': 'onDocumentMouseDown($event)',
    '(window:scroll)': 'onScroll()',
  },
  imports: [TranslatePipe, UiBadge, UiIcon],
  template: `
    @if (menu(); as m) {
      <div
        role="menu"
        [attr.aria-label]="('ux.wordContextMenuLabel' | t) + ': ' + m.word"
        [style.left.px]="position().left"
        [style.top.px]="position().top"
        (contextmenu)="$event.preventDefault()"
        class="fixed z-[60] w-[280px] rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-2 shadow-2xl text-left space-y-1.5"
      >
        <!-- Word Header + Live Translation Preview -->
        <div class="rounded-xl bg-[var(--color-surface-canvas)] px-3 py-2.5 space-y-1">
          <div class="flex items-start justify-between gap-2">
            <span
              class="text-sm font-extrabold text-[var(--color-text-primary)] break-words min-w-0"
              [attr.lang]="m.targetLanguage"
            >
              {{ lookupResult()?.lemma || m.word }}
            </span>
            <button
              type="button"
              (click)="close()"
              [attr.aria-label]="'common.close' | t"
              class="inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-md text-[var(--color-text-secondary)] hover:bg-[var(--color-surface-subtle)] hover:text-[var(--color-text-primary)] cursor-pointer"
            >
              <ll-icon name="x" [size]="12" />
            </button>
          </div>

          @if (lookingUp()) {
            <div class="flex items-center gap-1.5 text-[11px] text-[var(--color-text-secondary)]">
              <span
                class="inline-block h-3 w-3 rounded-full border-2 border-[var(--color-primary)] border-t-transparent animate-spin"
                aria-hidden="true"
              ></span>
              <span>{{ 'ux.lookingUpWord' | t }}</span>
            </div>
          } @else if (lookupResult(); as res) {
            <p class="text-xs font-semibold text-[var(--color-primary-on-soft)]">
              {{ res.translation }}
            </p>
            <div class="flex flex-wrap items-center gap-1 pt-0.5">
              @if (res.pronunciationIpa) {
                <span class="text-[11px] font-mono text-[var(--color-text-secondary)] mr-1">
                  {{ res.pronunciationIpa }}
                </span>
              }
              @if (res.partOfSpeech) {
                <ll-badge tone="neutral">{{ res.partOfSpeech }}</ll-badge>
              }
            </div>
          }
        </div>

        <!-- Primary Action: Add to Dictionary -->
        @if (isAlreadySaved()) {
          <div
            role="menuitem"
            aria-disabled="true"
            class="flex items-center gap-2.5 rounded-xl bg-[var(--color-success-soft)] px-3 py-2 text-xs font-bold text-[var(--color-success)]"
          >
            <ll-icon name="check" [size]="14" />
            <span>{{ 'vocab.savedInDictBadge' | t }}</span>
          </div>
        } @else if (manualMode()) {
          <form (submit)="onSaveManual($event)" class="p-2 space-y-2 rounded-xl bg-[var(--color-surface-canvas)]">
            <label for="ctx-manual-translation" class="block text-[11px] font-bold text-[var(--color-text-secondary)]">
              {{ 'vocab.translationLabel' | t }}
            </label>
            <input
              id="ctx-manual-translation"
              type="text"
              [value]="manualTranslation()"
              (input)="manualTranslation.set($any($event.target).value)"
              [placeholder]="'ux.enterTranslationPlaceholder' | t"
              autofocus
              class="w-full rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-card)] px-2.5 py-1.5 text-xs text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none"
            />
            <div class="flex justify-end gap-1.5">
              <button
                type="button"
                (click)="manualMode.set(false)"
                class="rounded-lg border border-[var(--color-border)] px-2.5 py-1 text-[11px] font-semibold text-[var(--color-text-secondary)] hover:text-[var(--color-text-primary)] cursor-pointer"
              >
                {{ 'common.cancel' | t }}
              </button>
              <button
                type="submit"
                [disabled]="saving() || !manualTranslation().trim()"
                class="rounded-lg bg-[var(--color-primary)] px-2.5 py-1 text-[11px] font-bold text-white hover:opacity-90 disabled:opacity-50 cursor-pointer"
              >
                {{ 'common.save' | t }}
              </button>
            </div>
          </form>
        } @else {
          <button
            type="button"
            role="menuitem"
            [disabled]="saving() || lookingUp()"
            (click)="onAddToDictionary()"
            class="w-full flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-bold text-[var(--color-primary-on-soft)] bg-[var(--color-primary-soft)]/70 hover:bg-[var(--color-primary)] hover:text-white transition-colors cursor-pointer disabled:opacity-60"
          >
            <ll-icon name="plus" [size]="14" />
            <span>{{ 'ux.addWordToDictMenu' | t }}</span>
          </button>
        }

        @if (saveError()) {
          <p class="px-3 text-[11px] font-medium text-[var(--color-danger)]">
            {{ 'common.errorGeneric' | t }}
          </p>
        }

        <div class="border-t border-[var(--color-border)] pt-1 space-y-0.5">
          @if (speechSupported()) {
            <button
              type="button"
              role="menuitem"
              (click)="onSpeak()"
              class="w-full flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-semibold text-[var(--color-text-primary)] hover:bg-[var(--color-surface-subtle)] transition-colors cursor-pointer"
            >
              <span aria-hidden="true">🔊</span>
              <span>{{ 'lesson.listen' | t }}</span>
            </button>
          }

          <button
            type="button"
            role="menuitem"
            (click)="onCopy()"
            class="w-full flex items-center gap-2.5 rounded-xl px-3 py-2 text-xs font-semibold text-[var(--color-text-primary)] hover:bg-[var(--color-surface-subtle)] transition-colors cursor-pointer"
          >
            <ll-icon [name]="copied() ? 'check' : 'copy'" [size]="14" />
            <span>{{ (copied() ? 'ux.copiedWord' : 'ux.copyWord') | t }}</span>
          </button>
        </div>
      </div>
    }
  `,
})
export class UiWordContextMenu {
  private readonly menuService = inject(WordContextMenuService);
  private readonly lookupService = inject(WordLookupService);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly speech = inject(SpeechService);
  private readonly hostRef = inject(ElementRef<HTMLElement>);
  private readonly document = inject(DOCUMENT);

  protected readonly menu = this.menuService.state;
  protected readonly speechSupported = this.speech.supported;

  protected readonly lookingUp = signal(false);
  protected readonly saving = signal(false);
  protected readonly saveError = signal(false);
  protected readonly savedLocally = signal(false);
  protected readonly copied = signal(false);
  protected readonly manualMode = signal(false);
  protected readonly manualTranslation = signal('');
  protected readonly lookupResult = signal<LexemeLookupDto | null>(null);

  protected readonly isAlreadySaved = computed(
    () => this.savedLocally() || Boolean(this.lookupResult()?.savedUserWordId),
  );

  protected readonly position = computed(() => {
    const m = this.menu();
    if (!m) return { left: 0, top: 0 };
    const win = this.document.defaultView;
    const vw = win?.innerWidth ?? 1280;
    const vh = win?.innerHeight ?? 800;
    const left = Math.max(
      VIEWPORT_PADDING_PX,
      Math.min(m.x, vw - MENU_WIDTH_PX - VIEWPORT_PADDING_PX),
    );
    const top = Math.max(
      VIEWPORT_PADDING_PX,
      Math.min(m.y, vh - MENU_HEIGHT_PX - VIEWPORT_PADDING_PX),
    );
    return { left, top };
  });

  private activeRequestId = 0;

  constructor() {
    effect(() => {
      const current = this.menu();
      const requestId = ++this.activeRequestId;

      this.lookupResult.set(null);
      this.saving.set(false);
      this.saveError.set(false);
      this.savedLocally.set(false);
      this.copied.set(false);
      this.manualMode.set(false);
      this.manualTranslation.set('');

      if (!current || !this.sessionStore.isAuthenticated()) {
        this.lookingUp.set(false);
        return;
      }

      this.lookingUp.set(true);
      void this.lookupService
        .lookup(current.word, current.targetLanguage, current.contextSentence, current.lessonId)
        .then((dto) => {
          if (this.activeRequestId === requestId) {
            this.lookupResult.set(dto);
          }
        })
        .catch(() => {
          // Graceful fallback: user can still save the word manually
        })
        .finally(() => {
          if (this.activeRequestId === requestId) {
            this.lookingUp.set(false);
          }
        });
    });
  }

  protected async onAddToDictionary(): Promise<void> {
    const current = this.menu();
    if (!current || this.saving() || this.isAlreadySaved()) return;

    const lookup = this.lookupResult();
    if (!lookup) {
      this.manualMode.set(true);
      return;
    }

    this.saving.set(true);
    this.saveError.set(false);
    try {
      const updated = await this.lookupService.saveToDictionary(lookup, current.contextSentence);
      this.lookupResult.set(updated);
      this.savedLocally.set(true);
    } catch {
      this.saveError.set(true);
    } finally {
      this.saving.set(false);
    }
  }

  protected async onSaveManual(event: Event): Promise<void> {
    event.preventDefault();
    const current = this.menu();
    const translation = this.manualTranslation().trim();
    if (!current || !translation || this.saving()) return;

    this.saving.set(true);
    this.saveError.set(false);
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: current.targetLanguage,
          lemma: current.word,
          translation,
          example: current.contextSentence.slice(0, 220),
          topic: current.lessonId ? 'Lesson' : 'Особисте',
          partOfSpeech: 'phrase',
          sourceType: current.lessonId ? 'Lesson' : 'Manual',
          sourceId: current.lessonId,
        }),
      );
      this.savedLocally.set(true);
      this.manualMode.set(false);
    } catch {
      this.saveError.set(true);
    } finally {
      this.saving.set(false);
    }
  }

  protected onSpeak(): void {
    const current = this.menu();
    if (!current) return;
    void this.speech.speak(this.lookupResult()?.lemma || current.word, current.targetLanguage);
    this.close();
  }

  private copyCloseTimer: ReturnType<typeof setTimeout> | null = null;

  protected onCopy(): void {
    const current = this.menu();
    if (!current) return;
    const text = this.lookupResult()?.lemma || current.word;
    void this.document.defaultView?.navigator?.clipboard?.writeText(text);
    this.copied.set(true);
    if (this.copyCloseTimer !== null) {
      clearTimeout(this.copyCloseTimer);
    }
    this.copyCloseTimer = setTimeout(() => {
      this.copyCloseTimer = null;
      if (this.menu() === current) {
        this.close();
      }
    }, 450);
  }

  protected close(): void {
    if (this.copyCloseTimer !== null) {
      clearTimeout(this.copyCloseTimer);
      this.copyCloseTimer = null;
    }
    this.menuService.close();
  }

  protected onEscape(): void {
    if (this.menu()) {
      this.close();
    }
  }

  protected onScroll(): void {
    if (this.menu() && !this.manualMode()) {
      this.close();
    }
  }

  protected onDocumentMouseDown(event: MouseEvent): void {
    if (!this.menu()) return;
    const target = event.target as Node | null;
    if (target && !this.hostRef.nativeElement.contains(target)) {
      this.close();
    }
  }
}
