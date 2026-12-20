import { Component, computed } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiCheckbox } from '../checkbox/ui-checkbox';
import { CharPaletteInput } from '../char-palette-input/char-palette-input';
import { UiIcon } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import { UiRichText } from '../rich-text/ui-rich-text';

@Component({
  selector: 'll-handbook-assessment',
  imports: [TranslatePipe, CharPaletteInput, UiCheckbox, UiInteractiveText, UiRichText, UiBadge, UiButton, UiIcon],
  host: { class: 'contents' },
  templateUrl: './handbook-assessment.html',
})
export class HandbookAssessment extends HandbookPart {
  protected readonly quizScore = computed(() => this.context().score.quiz);
  // Self-check Quiz
  protected quizChoice(questionIndex: number): number | undefined {
    return this.state().quizAnswers[String(questionIndex)];
  }

  protected selectQuizOption(questionIndex: number, optionIndex: number): void {
    this.updateState(
      (prev) => ({
        ...prev,
        quizAnswers: { ...prev.quizAnswers, [String(questionIndex)]: optionIndex },
      }),
      `handbook-quiz-${questionIndex}`,
    );
  }

  protected resetQuiz(): void {
    this.updateState(
      (prev) => ({
        ...prev,
        quizAnswers: {},
      }),
      'handbook-quiz',
    );
  }

  // Review checklist
  protected isChecklistItemDone(key: string): boolean {
    return this.state().checklistDone.includes(key);
  }

  protected toggleChecklistItem(key: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.checklistDone.includes(key);
        const checklistDone = exists
          ? prev.checklistDone.filter((k) => k !== key)
          : [...prev.checklistDone, key];
        return { ...prev, checklistDone };
      },
      'handbook-review',
    );
  }

  // Practical Mission
  protected isMissionCriterionChecked(index: number): boolean {
    return this.state().missionCriteria.includes(index);
  }

  protected toggleMissionCriterion(index: number): void {
    this.updateState(
      (prev) => {
        const exists = prev.missionCriteria.includes(index);
        const missionCriteria = exists
          ? prev.missionCriteria.filter((i) => i !== index)
          : [...prev.missionCriteria, index];
        return { ...prev, missionCriteria };
      },
      'handbook-mission',
    );
  }

  protected onMissionTextChange(text: string): void {
    this.updateState((prev) => ({ ...prev, missionText: text }), 'handbook-mission');
  }
}
