import { Component, computed, input } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookQuizQuestion } from './handbook.models';

@Component({
  selector: 'll-handbook-quiz-block',
  imports: [TranslatePipe, UiRichText, UiBadge, UiButton, UiIcon],
  host: { class: 'contents' },
  templateUrl: './handbook-quiz-block.html',
})
export class HandbookQuizBlock extends HandbookPart {
  readonly questions = input.required<readonly HandbookQuizQuestion[]>();
  readonly questionOffset = input(0);
  readonly variant = input<'cards' | 'compact'>('cards');
  readonly heading = input<string>('');

  protected readonly blockScore = computed(() => {
    const offset = this.questionOffset();
    const qs = this.questions();
    const answers = this.state().quizAnswers;
    let answered = 0;
    let correct = 0;
    qs.forEach((q, idx) => {
      const choice = answers[String(offset + idx)];
      if (choice === undefined || choice >= q.options.length) return;
      answered++;
      if (choice === q.answer) correct++;
    });
    return { answered, correct, total: qs.length };
  });

  protected quizChoice(localIndex: number): number | undefined {
    return this.state().quizAnswers[String(this.questionOffset() + localIndex)];
  }

  protected selectQuizOption(localIndex: number, optionIndex: number): void {
    const globalIndex = this.questionOffset() + localIndex;
    this.updateState(
      (prev) => ({
        ...prev,
        quizAnswers: { ...prev.quizAnswers, [String(globalIndex)]: optionIndex },
      }),
      `handbook-quiz-${globalIndex}`,
    );
  }

  protected resetQuiz(): void {
    const offset = this.questionOffset();
    const count = this.questions().length;
    this.updateState(
      (prev) => {
        const nextAnswers = { ...prev.quizAnswers };
        for (let i = 0; i < count; i++) {
          delete nextAnswers[String(offset + i)];
        }
        return { ...prev, quizAnswers: nextAnswers };
      },
      'handbook-quiz',
    );
  }
}
