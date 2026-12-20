import { Component, inject } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiRichTextEditor,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../../shared/ui';
import { BlockEditorStore } from './block-editor.store';

@Component({
  selector: 'll-lesson-activities',
  imports: [UiCard, UiIcon, UiField, UiInput, UiButton, UiRichTextEditor, UiSelect, UiTextarea, TranslatePipe],
  templateUrl: './lesson-activities.html',
})
export class LessonActivities {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);
  // --- Activities: Practice, Quiz, Review Lists, Mission ---
  protected updatePracticeWordsCsv(csv: string): void {
    this.store.edit((d) => {
      d.practice.words = csv
        .split(',')
        .map((w) => w.trim())
        .filter((w) => w.length > 0);
    });
  }

  protected addGapExercise(): void {
    this.store.edit((d) => {
      d.practice.gaps.push({ prompt: this.i18n.translate('editor.gap'), solution: '' });
    });
  }

  protected updateGapExercise(idx: number, field: 'prompt' | 'solution', value: string): void {
    this.store.edit((d) => {
      d.practice.gaps[idx][field] = value;
    });
  }

  protected removeGapExercise(idx: number): void {
    this.store.edit((d) => {
      d.practice.gaps.splice(idx, 1);
    });
  }

  protected addTranslationExercise(): void {
    this.store.edit((d) => {
      d.practice.translations.push({ prompt: '', solution: '' });
    });
  }

  protected updateTranslationExercise(
    idx: number,
    field: 'prompt' | 'solution',
    value: string,
  ): void {
    this.store.edit((d) => {
      d.practice.translations[idx][field] = value;
    });
  }

  protected removeTranslationExercise(idx: number): void {
    this.store.edit((d) => {
      d.practice.translations.splice(idx, 1);
    });
  }

  protected addQuizQuestion(): void {
    this.store.edit((d) => {
      d.quiz.push({
        prompt: '',
        options: [
          this.i18n.translate('editor.option', { index: 'A' }),
          this.i18n.translate('editor.option', { index: 'B' }),
          this.i18n.translate('editor.option', { index: 'C' }),
        ],
        answer: 0,
        why: '',
      });
    });
  }

  protected updateQuizQuestion(idx: number, field: 'prompt' | 'why', value: string): void {
    this.store.edit((d) => {
      d.quiz[idx][field] = value;
    });
  }

  protected updateQuizOption(qIdx: number, oIdx: number, value: string): void {
    this.store.edit((d) => {
      d.quiz[qIdx].options[oIdx] = value;
    });
  }

  protected updateQuizAnswer(qIdx: number, value: string): void {
    const parsed = Number.parseInt(value, 10);
    if (!Number.isFinite(parsed)) return;
    this.store.edit((d) => {
      d.quiz[qIdx].answer = parsed;
    });
  }

  protected quizAnswerOptions(options: readonly string[]): readonly UiSelectOption[] {
    return options.map((opt, idx) => ({
      value: String(idx),
      label: `#${idx + 1}: ${opt || '...'}`,
    }));
  }

  protected removeQuizQuestion(idx: number): void {
    this.store.edit((d) => {
      d.quiz.splice(idx, 1);
    });
  }

  protected updateMission(field: 'title' | 'prompt', value: string): void {
    this.store.edit((d) => {
      d.mission = { ...d.mission, [field]: value };
    });
  }

  protected updateMissionCriteriaLines(text: string): void {
    this.store.edit((d) => {
      d.mission = {
        ...d.mission,
        criteria: text
          .split('\n')
          .map((l) => l.trim())
          .filter((l) => l.length > 0),
      };
    });
  }
}
