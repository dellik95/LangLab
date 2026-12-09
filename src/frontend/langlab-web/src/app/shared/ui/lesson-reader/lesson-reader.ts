import { Component, computed, input, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert } from '../alert/ui-alert';
import { UiBadge } from '../badge/ui-badge';
import { UiCard } from '../card/ui-card';
import { CharPaletteInput } from '../char-palette-input/char-palette-input';
import { TargetText } from '../target-text/target-text';

@Component({
  selector: 'll-lesson-reader',
  imports: [CharPaletteInput, TargetText, TranslatePipe, UiAlert, UiBadge, UiCard],
  templateUrl: './lesson-reader.html',
})
export class LessonReader {
  readonly title = input.required<string>();
  readonly summary = input<string>('');
  readonly moduleTitle = input<string>('');
  readonly targetLanguage = input<string>('es');
  readonly theoryText = input<string>('');
  readonly examplesText = input<string>('');
  readonly previewMode = input(false);
  readonly showPracticeInput = input(true);

  protected readonly practiceText = signal('');

  protected readonly theoryParagraphs = computed(() =>
    this.theoryText()
      .split(/\r?\n\r?\n/)
      .map((p) => p.trim())
      .filter((p) => p.length > 0),
  );

  protected readonly exampleLines = computed(() =>
    this.examplesText()
      .split(/\r?\n/)
      .map((line) => line.trim())
      .filter((line) => line.length > 0),
  );
}
