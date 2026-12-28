import { Component, input } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { CharPaletteInput } from '../char-palette-input/char-palette-input';
import { UiCheckbox } from '../checkbox/ui-checkbox';
import { UiIcon } from '../icon/ui-icon';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookMission } from './handbook.models';

@Component({
  selector: 'll-handbook-mission-block',
  imports: [TranslatePipe, CharPaletteInput, UiCheckbox, UiIcon, UiRichText],
  host: { class: 'contents' },
  templateUrl: './handbook-mission-block.html',
})
export class HandbookMissionBlock extends HandbookPart {
  readonly mission = input.required<HandbookMission>();
  readonly criteriaOffset = input(0);
  readonly variant = input<'card' | 'banner'>('card');

  protected isMissionCriterionChecked(localIndex: number): boolean {
    return this.state().missionCriteria.includes(this.criteriaOffset() + localIndex);
  }

  protected toggleMissionCriterion(localIndex: number): void {
    const idx = this.criteriaOffset() + localIndex;
    this.updateState(
      (prev) => {
        const exists = prev.missionCriteria.includes(idx);
        const missionCriteria = exists
          ? prev.missionCriteria.filter((i) => i !== idx)
          : [...prev.missionCriteria, idx];
        return { ...prev, missionCriteria };
      },
      'handbook-mission',
    );
  }

  protected onMissionTextChange(text: string): void {
    this.updateState((prev) => ({ ...prev, missionText: text }), 'handbook-mission');
  }
}
