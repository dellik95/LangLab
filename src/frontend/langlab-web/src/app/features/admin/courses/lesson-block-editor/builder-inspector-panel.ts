import { Component, computed, inject, input, model } from '@angular/core';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { newActionId } from '../../../../core/api/action-id';
import type {
  HandbookAccentTone,
  HandbookBlockKind,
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
  UiIconName,
  UiIconPicker,
  UiInput,
  UiSelect,
  UiTextarea,
} from '../../../../shared/ui';
import type { PublicationStatusValue } from '../admin-courses-api.service';
import type { LessonCmsDetailDto } from '../lesson-editing-api.service';
import {
  BlockEditorStore,
  type BlockPartKind,
  type BuilderInspectorTab,
} from './block-editor.store';
import { BlockFields } from './block-fields';
import { duplicateBlock, insertBlock } from './block-document';
import {
  ACCENT_SWATCHES,
  blockKindIcon,
  blockKindLabelKey,
  INSPECTOR_ICON_CHOICES,
  VARIANT_OPTIONS_BY_KIND,
} from './lesson-block-studio.helpers';

interface BlockPartChip {
  readonly part: BlockPartKind;
  readonly icon: UiIconName;
  readonly count?: number;
}

const PART_TO_KIND: Record<BlockPartKind, HandbookBlockKind> = {
  notes: 'theory',
  media: 'media',
  callout: 'callout',
  dialogue: 'dialogue',
  tables: 'grammar-table',
  examples: 'vocabulary',
  letters: 'alphabet',
};

@Component({
  selector: 'll-builder-inspector-panel',
  imports: [
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCheckbox,
    UiField,
    UiIcon,
    UiIconPicker,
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

  protected readonly selectedBlockParts = computed<readonly BlockPartChip[]>(() => {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return [];
    const b = loc.block;
    const parts: BlockPartChip[] = [];
    if (b.notes.length > 0) parts.push({ part: 'notes', icon: 'book-open', count: b.notes.length });
    if (b.media) parts.push({ part: 'media', icon: 'image' });
    if (b.callout) parts.push({ part: 'callout', icon: 'lightbulb' });
    if (b.dialogue.length > 0) parts.push({ part: 'dialogue', icon: 'message', count: b.dialogue.length });
    if (b.tables.length > 0) parts.push({ part: 'tables', icon: 'layers', count: b.tables.length });
    if (b.examples.length > 0) parts.push({ part: 'examples', icon: 'sparkles', count: b.examples.length });
    if (b.letters.length > 0) parts.push({ part: 'letters', icon: 'globe', count: b.letters.length });
    return parts;
  });

  protected readonly variantOptionsForSelected = computed(() => {
    const loc = this.store.selectedBlockLocation();
    if (!loc) return [];
    const part = this.store.selectedPart();
    const effectiveKind = part ? PART_TO_KIND[part] : loc.block.kind;
    return VARIANT_OPTIONS_BY_KIND[effectiveKind] ?? [];
  });

  protected extractSelectedPartToBlock(): void {
    const loc = this.store.selectedBlockLocation();
    const part = this.store.selectedPart();
    if (!loc || !part || this.selectedBlockParts().length <= 1) return;

    const kind = PART_TO_KIND[part];
    const partTitle = this.i18n.translate('builder.part_' + part);

    this.store.edit((doc) => {
      const src = doc.sections[loc.sectionIndex]?.blocks[loc.blockIndex];
      if (!src) return;

      const extracted = {
        id: newActionId(),
        kind,
        title: partTitle,
        notes: [] as string[],
        tables: part === 'tables' ? structuredClone(src.tables) : undefined,
        examples: part === 'examples' ? structuredClone(src.examples) : undefined,
        dialogue: part === 'dialogue' ? structuredClone(src.dialogue) : undefined,
        callout: part === 'callout' && src.callout ? structuredClone(src.callout) : undefined,
        media: part === 'media' && src.media ? structuredClone(src.media) : undefined,
        letters: part === 'letters' ? structuredClone(src.letters) : undefined,
      };
      if (part === 'notes') extracted.notes = [...src.notes];

      if (part === 'notes') src.notes = [];
      else if (part === 'media') src.media = null;
      else if (part === 'callout') src.callout = null;
      else if (part === 'dialogue') src.dialogue = [];
      else if (part === 'tables') src.tables = [];
      else if (part === 'examples') src.examples = [];
      else if (part === 'letters') src.letters = [];

      const created = insertBlock(doc, loc.sectionIndex, extracted, loc.blockIndex + 1);
      this.store.selection.set({
        kind: 'block',
        sectionId: loc.section.id,
        blockId: created.id,
        part: null,
      });
    });
  }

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
