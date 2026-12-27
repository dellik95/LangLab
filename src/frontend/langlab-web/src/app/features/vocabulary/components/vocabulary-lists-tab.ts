import { Component, input, output } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LessonLexemeItemDto } from '../../../core/vocabulary/vocabulary.models';
import { UiBadge, UiButton, UiCard, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiInteractiveText } from '../../../shared/ui/word-popover/ui-interactive-text';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-vocabulary-lists-tab',
  host: { class: 'block' },
  imports: [TranslatePipe, UiBadge, UiButton, UiCard, UiIcon, UiInteractiveText, UiSpeakButton, UiStateBox],
  template: `
    @if (loading() && lexemes().length === 0) {
      <ll-state-box kind="loading" [title]="'common.loading' | t" />
    } @else if (!lexemes().length) {
      <ll-state-box kind="empty" [title]="'common.noResults' | t" />
    } @else {
      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        @for (lex of lexemes(); track lex.lexemeId) {
          <ll-card>
            <div class="h-full flex flex-col justify-between space-y-3">
              <div class="space-y-2">
                <div class="flex items-center justify-between gap-2">
                  <div class="flex items-center gap-1.5">
                    @if (lex.levelCode) {
                      <ll-badge tone="primary">{{ lex.levelCode }}</ll-badge>
                    }
                    @if (lex.partOfSpeech) {
                      <ll-badge tone="neutral">{{ lex.partOfSpeech }}</ll-badge>
                    }
                  </div>
                  <ll-speak-button [text]="lex.lemma" size="sm" [ariaLabel]="'lesson.listen' | t" />
                </div>

                <div>
                  <div class="text-base font-extrabold text-[var(--color-text-primary)]" lang="es">
                    {{ lex.lemma }}
                  </div>
                  @if (lex.pronunciationIpa) {
                    <div class="text-[11px] font-mono text-[var(--color-text-secondary)]">
                      {{ lex.pronunciationIpa }}
                    </div>
                  }
                </div>

                <p class="text-sm font-semibold text-[var(--color-text-primary)]">
                  {{ lex.translation }}
                </p>

                @if (lex.contextExample) {
                  <p class="text-xs text-[var(--color-text-secondary)] italic">
                    «<ll-interactive-text [text]="lex.contextExample" targetLanguage="es" />»
                  </p>
                }
              </div>

              <div class="pt-2 border-t border-[var(--color-border)]">
                @if (lex.savedUserWordId) {
                  <ll-badge tone="success">
                    <ll-icon name="check" [size]="12" />
                    <span>{{ 'vocab.savedInDictBadge' | t }}</span>
                  </ll-badge>
                } @else {
                  <ll-button size="sm" variant="secondary" (clicked)="saveLexeme.emit(lex)">
                    <ll-icon name="plus" [size]="13" />
                    <span>{{ 'vocab.saveToDictBtn' | t }}</span>
                  </ll-button>
                }
              </div>
            </div>
          </ll-card>
        }
      </div>
    }
  `,
})
export class VocabularyListsTab {
  readonly lexemes = input.required<readonly LessonLexemeItemDto[]>();
  readonly loading = input(false);
  readonly saveLexeme = output<LessonLexemeItemDto>();
}
