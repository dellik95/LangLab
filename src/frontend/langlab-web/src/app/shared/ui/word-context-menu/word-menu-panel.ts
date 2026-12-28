import { DOCUMENT } from '@angular/common';
import { Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon } from '../icon/ui-icon';
import type { WordMenuView } from './word-menu-coordinator';
import { WordSurface } from './word-surface';

const MENU_WIDTH_PX = 292;
const MENU_HEIGHT_PX = 316;
const VIEWPORT_PADDING_PX = 12;

@Component({
  selector: 'll-word-menu-panel',
  host: { '(window:scroll)': 'onScroll()' },
  imports: [WordSurface, RouterLink, TranslatePipe, UiBadge, UiIcon],
  templateUrl: './word-menu-panel.html',
})
export class WordMenuPanel {
  private readonly document = inject(DOCUMENT);
  readonly view = input.required<WordMenuView>();
  readonly dismissed = output<void>();
  readonly translationChange = output<string>();
  readonly save = output<void>();
  readonly cancel = output<void>();
  readonly speak = output<void>();
  readonly copy = output<void>();
  readonly add = output<void>();
  readonly translate = output<void>();
  readonly toggleContext = output<void>();

  protected readonly position = computed(() => {
    const m = this.view().menu;
    if (!m) return { left: 0, top: 0 };
    const win = this.document.defaultView;
    const vw = win?.innerWidth ?? 1280;
    const vh = win?.innerHeight ?? 800;
    const left = Math.max(
      VIEWPORT_PADDING_PX,
      Math.min(m.x, vw - MENU_WIDTH_PX - VIEWPORT_PADDING_PX),
    );
    if (this.view().manualMode) return { left, top: VIEWPORT_PADDING_PX };
    const fitsBelow = m.y + MENU_HEIGHT_PX <= vh - VIEWPORT_PADDING_PX;
    const top = fitsBelow
      ? Math.max(VIEWPORT_PADDING_PX, m.y)
      : Math.max(VIEWPORT_PADDING_PX, Math.min(m.y - MENU_HEIGHT_PX - VIEWPORT_PADDING_PX, vh - MENU_HEIGHT_PX - VIEWPORT_PADDING_PX));
    return { left, top };
  });

  protected onScroll(): void {
    if (!this.view().manualMode) this.dismissed.emit();
  }
}
