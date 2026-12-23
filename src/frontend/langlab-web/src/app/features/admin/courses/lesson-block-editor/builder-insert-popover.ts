import { Component, computed, inject, output, signal } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import type { HandbookBlockKind } from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiIcon, UiInput } from '../../../../shared/ui';
import { PALETTE_CATEGORIES, STUDIO_BLOCK_PALETTE } from './lesson-block-studio.helpers';

@Component({
  selector: 'll-builder-insert-popover',
  imports: [TranslatePipe, UiIcon, UiInput],
  templateUrl: './builder-insert-popover.html',
})
export class BuilderInsertPopover {
  private readonly i18n = inject(I18nStore);
  readonly pick = output<HandbookBlockKind>();
  readonly closed = output<void>();

  protected readonly search = signal('');

  protected readonly groups = computed(() => {
    const q = this.search().trim().toLowerCase();
    return PALETTE_CATEGORIES.map((cat) => ({
      ...cat,
      items: STUDIO_BLOCK_PALETTE.filter((item) => {
        if (item.category !== cat.id) return false;
        if (!q) return true;
        return (
          this.i18n.translate(item.labelKey).toLowerCase().includes(q) ||
          item.kind.includes(q) ||
          item.keywords.some((k) => k.includes(q))
        );
      }),
    })).filter((g) => g.items.length > 0);
  });
}
