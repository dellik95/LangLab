import { Component, computed, inject, input, model } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import type {
  HandbookAccentTone,
  HandbookBlockVariant,
  HandbookBorderStyle,
  HandbookHeroVariant,
  HandbookRadius,
  HandbookSpacing,
  HandbookSurface,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiBadge,
  UiButton,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiTextarea,
} from '../../../../shared/ui';
import type { PublicationStatusValue } from '../admin-courses-api.service';
import type { LessonCmsDetailDto } from '../lesson-editing-api.service';
import { BlockEditorStore, type BuilderInspectorTab } from './block-editor.store';
import { BlockFields } from './block-fields';
import { duplicateBlock } from './block-document';
import {
  ACCENT_SWATCHES,
  blockKindIcon,
  blockKindLabelKey,
  INSPECTOR_ICON_CHOICES,
  VARIANT_OPTIONS_BY_KIND,
} from './lesson-block-studio.helpers';

@Component({
  selector: 'll-builder-inspector-panel',
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCheckbox,
    UiField,
    UiIcon,
    UiInput,
    UiSelect,
    UiTextarea,
    BlockFields,
  ],
  templateUrl: './builder-inspector-panel.html',
})
export class BuilderInspectorPanel {
  protected readonly store = inject(BlockEditorStore);
  private readonly i18n = inject(I18nStore);

  readonly embeddedMode = input.required<boolean>();
  readonly lessonDetail = input.required<LessonCmsDetailDto | null>();
  readonly status = model.required<PublicationStatusValue>();
  readonly changeSummary = model.required<string>();
  readonly isDemoPreview = model.required<boolean>();

  protected readonly blockKindIcon = blockKindIcon;
  protected readonly blockKindLabelKey = blockKindLabelKey;
  protected readonly accentSwatches = ACCENT_SWATCHES;
  protected readonly iconChoices = INSPECTOR_ICON_CHOICES;

  protected readonly inspectorTabs: readonly { readonly id: BuilderInspectorTab; readonly labelKey: string }[] = [
    { id: 'content', labelKey: 'builder.insContent' },
    { id: 'layout', labelKey: 'builder.insLayout' },
    { id: 'style', labelKey: 'builder.insStyle' },
    { id: 'behavior', labelKey: 'builder.insBehavior' },
  ];

  protected readonly statusOptions = computed(() =>
    (['Draft', 'Published', 'Archived'] as const).map((value) => ({
      value,
      label: this.i18n.translate('admin.status' + value),
    })),
  );

  protected readonly heroVariants: readonly { readonly value: HandbookHeroVariant; readonly labelKey: string }[] = [
    { value: 'split', labelKey: 'builder.heroSplit' },
    { value: 'banner', labelKey: 'builder.heroBanner' },
    { value: 'minimal', labelKey: 'builder.heroMinimal' },
  ];

  protected readonly spacingOptions: readonly { readonly value: HandbookSpacing; readonly labelKey: string }[] = [
    { value: 'compact', labelKey: 'builder.spacingCompact' },
    { value: 'normal', labelKey: 'builder.spacingNormal' },
    { value: 'relaxed', labelKey: 'builder.spacingRelaxed' },
  ];

  protected readonly surfaceOptions: readonly { readonly value: HandbookSurface; readonly labelKey: string }[] = [
    { value: 'default', labelKey: 'builder.surfaceDefault' },
    { value: 'card', labelKey: 'builder.surfaceCard' },
    { value: 'subtle', labelKey: 'builder.surfaceSubtle' },
    { value: 'tinted', labelKey: 'builder.surfaceTinted' },
    { value: 'transparent', labelKey: 'builder.surfaceTransparent' },
  ];

  protected readonly borderOptions: readonly { readonly value: HandbookBorderStyle; readonly labelKey: string }[] = [
    { value: 'solid', labelKey: 'builder.borderSolid' },
    { value: 'dashed', labelKey: 'builder.borderDashed' },
    { value: 'none', labelKey: 'builder.borderNone' },
  ];

  protected readonly radiusOptions: readonly { readonly value: HandbookRadius; readonly labelKey: string }[] = [
    { value: 'md', labelKey: 'builder.radiusMd' },
    { value: 'xl', labelKey: 'builder.radiusXl' },
    { value: '2xl', labelKey: 'builder.radius2xl' },
  ];

  protected readonly variantOptionsForSelected = computed(() => {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return [];
    return VARIANT_OPTIONS_BY_KIND[loc.block.kind] ?? [];
  });

  // --- Block Quick Actions ---
  protected duplicateSelectedBlock(): void {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return;
    this.store.edit((doc) => {
      const title = loc.block.title ? this.i18n.translate('editor.copy', { title: loc.block.title }) : '';
      const copy = duplicateBlock(doc, loc.sectionIndex, loc.blockIndex, title);
      this.store.selection.set({ kind: 'block', sectionId: loc.section.id, blockId: copy.id });
    });
  }

  protected deleteSelectedBlock(): void {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return;
    this.store.edit((doc) => {
      doc.sections[loc.sectionIndex]?.blocks.splice(loc.blockIndex, 1);
    });
    const updatedSec = this.store.doc().sections[loc.sectionIndex];
    const nextBlk = updatedSec?.blocks[Math.min(loc.blockIndex, (updatedSec?.blocks.length ?? 1) - 1)];
    if (nextBlk) {
      this.store.selection.set({ kind: 'block', sectionId: updatedSec.id, blockId: nextBlk.id });
    } else if (updatedSec) {
      this.store.selection.set({ kind: 'section', sectionId: updatedSec.id });
    } else {
      this.store.selection.set({ kind: 'header' });
    }
  }

  // --- Block Layout / Style / Behavior Mutators ---
  protected setBlockVariant(variant: HandbookBlockVariant): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.layout.variant = variant;
    });
  }

  protected setBlockColSpan(colSpan: 1 | 2 | 3 | 'full'): void {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return;
    this.store.edit((doc) => {
      const sec = doc.sections[loc.sectionIndex];
      const blk = sec?.blocks[loc.blockIndex];
      if (!sec || !blk) return;
      blk.layout.colSpan = colSpan;
      if (colSpan !== 'full' && sec.layout.columns < Math.max(2, colSpan)) {
        sec.layout.columns = colSpan === 3 ? 3 : 2;
      }
    });
  }

  protected setBlockSpacing(spacing: HandbookSpacing): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.layout.spacing = spacing;
    });
  }

  protected setBlockAlign(align: 'left' | 'center'): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.layout.align = align;
    });
  }

  protected setBlockShowTitle(show: boolean): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.layout.showTitle = show;
    });
  }

  protected setBlockAccent(accent: HandbookAccentTone): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.style.accent = accent;
    });
  }

  protected setBlockSurface(surface: HandbookSurface): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.style.surface = surface;
    });
  }

  protected setBlockBorder(border: HandbookBorderStyle): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.style.border = border;
    });
  }

  protected setBlockRadius(radius: HandbookRadius): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.style.radius = radius;
    });
  }

  protected setBlockIcon(icon: string | null): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.style.icon = icon;
    });
  }

  protected setBlockBehavior(
    field:
      | 'collapsible'
      | 'defaultCollapsed'
      | 'showPhonetics'
      | 'showTranslations'
      | 'revealTranslationsOnClick'
      | 'showAudio'
      | 'interactiveWords'
      | 'hiddenInStudentView',
    checked: boolean,
  ): void {
    const id = this.store.selectedId();
    if (!id) return;
    this.store.editBlock(id, (b) => {
      b.behavior[field] = checked;
      if (field === 'collapsible' && !checked) b.behavior.defaultCollapsed = false;
      if (field === 'showTranslations' && !checked) b.behavior.revealTranslationsOnClick = false;
    });
  }

  // --- Section Mutators ---
  protected updateSectionText(field: 'label' | 'title' | 'description', value: string): void {
    const loc = this.store.selectedSectionLocation();
    if (!loc) return;
    this.store.editSection(loc.section.id, (sec) => {
      sec[field] = value;
    });
  }

  protected setSectionColumns(columns: 1 | 2 | 3): void {
    const loc = this.store.selectedSectionLocation();
    if (!loc) return;
    this.store.editSection(loc.section.id, (sec) => {
      sec.layout.columns = columns;
    });
  }

  protected setSectionSpacing(spacing: HandbookSpacing): void {
    const loc = this.store.selectedSectionLocation();
    if (!loc) return;
    this.store.editSection(loc.section.id, (sec) => {
      sec.layout.spacing = spacing;
    });
  }

  protected setSectionSurface(surface: 'card' | 'flat' | 'highlighted'): void {
    const loc = this.store.selectedSectionLocation();
    if (!loc) return;
    this.store.editSection(loc.section.id, (sec) => {
      sec.layout.surface = surface;
    });
  }

  protected setSectionToggle(field: 'showNumber' | 'collapsible' | 'defaultCollapsed', checked: boolean): void {
    const loc = this.store.selectedSectionLocation();
    if (!loc) return;
    this.store.editSection(loc.section.id, (sec) => {
      sec.layout[field] = checked;
      if (field === 'collapsible' && !checked) sec.layout.defaultCollapsed = false;
    });
  }

  // --- Header / Lesson Settings Mutators ---
  protected setHeroVariant(variant: HandbookHeroVariant): void {
    this.store.edit((doc) => {
      doc.heroLayout.variant = variant;
    });
  }

  protected setShowSummaryBanner(checked: boolean): void {
    this.store.edit((doc) => {
      doc.heroLayout.showSummaryBanner = checked;
    });
  }

  protected setHeroImageUrl(url: string): void {
    this.store.edit((doc) => {
      doc.heroImageUrl = url.trim() || null;
    });
  }

  protected updateDocMeta(field: 'location' | 'estimatedMinutes' | 'xpReward', value: string): void {
    this.store.edit((doc) => {
      if (field === 'location') doc.location = value;
      else if (field === 'estimatedMinutes') doc.estimatedMinutes = Number.parseInt(value, 10) || 15;
      else doc.xpReward = Number.parseInt(value, 10) || 60;
    });
  }

  protected addObjective(): void {
    this.store.edit((doc) => {
      doc.objectives.push('');
    });
  }

  protected updateObjective(idx: number, value: string): void {
    this.store.edit((doc) => {
      doc.objectives[idx] = value;
    });
  }

  protected removeObjective(idx: number): void {
    this.store.edit((doc) => {
      doc.objectives.splice(idx, 1);
    });
  }
}
