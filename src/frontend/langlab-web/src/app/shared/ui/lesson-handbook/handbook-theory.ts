import { Component, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiRichText } from '../rich-text/ui-rich-text';
import type { HandbookBlock, HandbookSection } from './handbook.models';
import {
  blockGridSpanClass,
  sectionBlocksGridClass,
  sectionSurfaceClass,
} from './handbook-layout.helpers';
import { UiHandbookBlockView } from './handbook-block-view';

@Component({
  selector: 'll-handbook-theory',
  imports: [TranslatePipe, UiRichText, UiHandbookBlockView],
  host: { class: 'contents' },
  templateUrl: './handbook-theory.html',
})
export class HandbookTheory extends HandbookPart {
  private readonly sectionCollapseOverrides = signal<ReadonlyMap<string, boolean>>(new Map());

  protected readonly sectionSurfaceClass = sectionSurfaceClass;
  protected readonly sectionBlocksGridClass = sectionBlocksGridClass;
  protected readonly blockGridSpanClass = blockGridSpanClass;

  protected visibleBlocks(sec: HandbookSection): readonly HandbookBlock[] {
    return sec.blocks.filter((b) => !b.behavior?.hiddenInStudentView);
  }

  protected isSectionCollapsed(sec: HandbookSection): boolean {
    if (sec.layout?.collapsible === false) return false;
    return (
      this.sectionCollapseOverrides().get(sec.id) ??
      (sec.layout?.defaultCollapsed === true || this.isSectionCompleted(sec.id))
    );
  }

  protected toggleSectionCollapsed(sec: HandbookSection): void {
    const collapsed = !this.isSectionCollapsed(sec);
    this.sectionCollapseOverrides.update((overrides) => new Map(overrides).set(sec.id, collapsed));
  }

  protected isSectionCompleted(sectionId: string): boolean {
    return this.state().completedSections.includes(sectionId);
  }

  protected toggleSectionCompleted(sectionId: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.completedSections.includes(sectionId);
        const completedSections = exists
          ? prev.completedSections.filter((id) => id !== sectionId)
          : [...prev.completedSections, sectionId];
        return { ...prev, completedSections };
      },
      `handbook-${sectionId}`,
    );
  }
}
