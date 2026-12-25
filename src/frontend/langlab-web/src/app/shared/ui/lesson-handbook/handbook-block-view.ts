import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon, UiIconName } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import { UiRichText } from '../rich-text/ui-rich-text';
import {
  detectBlockKind,
  type HandbookBlock,
  type HandbookTable,
} from './handbook.models';
import { HandbookAlphabet } from './handbook-alphabet';
import { HandbookAccordionBlock } from './handbook-accordion-block';
import { HandbookCategorizeBlock } from './handbook-categorize-block';
import { HandbookExamples } from './handbook-examples';
import { HandbookGames } from './handbook-games';
import { HandbookListeningBlock } from './handbook-listening-block';
import { HandbookPractice } from './handbook-practice';
import { HandbookQuizBlock } from './handbook-quiz-block';
import { HandbookReviewListBlock } from './handbook-review-list-block';
import { HandbookMissionBlock } from './handbook-mission-block';
import { HandbookTrueFalseBlock } from './handbook-true-false-block';
import { ICON_PICKER_OPTIONS } from '../icon-picker/ui-icon-picker';

const VALID_ICONS = new Set<string>(ICON_PICKER_OPTIONS.map((o) => o.value));

@Component({
  selector: 'll-handbook-block-view',
  imports: [
    TranslatePipe,
    UiBadge,
    UiIcon,
    UiInteractiveText,
    UiRichText,
    HandbookAlphabet,
    HandbookAccordionBlock,
    HandbookCategorizeBlock,
    HandbookExamples,
    HandbookGames,
    HandbookListeningBlock,
    HandbookPractice,
    HandbookQuizBlock,
    HandbookReviewListBlock,
    HandbookMissionBlock,
    HandbookTrueFalseBlock,
  ],
  host: { class: 'block min-w-0' },
  templateUrl: './handbook-block-view.html',
})
export class UiHandbookBlockView extends HandbookPart {
  readonly block = input.required<HandbookBlock>();
  readonly sectionId = input.required<string>();
  readonly sectionTitle = input<string>('');
  readonly builderMode = input(false);
  readonly selectedPart = input<string | null>(null);
  readonly titleChange = output<string>();
  readonly partSelect = output<string>();

  protected readonly kind = computed(() => detectBlockKind(this.block()));
  protected readonly layout = computed(() => this.block().layout ?? null);
  protected readonly style = computed(() => this.block().style ?? null);
  protected readonly behavior = computed(() => this.block().behavior ?? null);
  protected readonly variant = computed(() => this.layout()?.variant ?? 'default');
  protected readonly showTitle = computed(() => this.layout()?.showTitle !== false);
  protected readonly showAudio = computed(() => this.behavior()?.showAudio !== false);
  protected readonly interactiveWords = computed(() => this.behavior()?.interactiveWords !== false);
  protected readonly showTranslations = computed(() => this.behavior()?.showTranslations !== false);
  protected readonly revealTranslations = computed(
    () => this.behavior()?.revealTranslationsOnClick === true,
  );
  protected readonly isCollapsible = computed(() => this.behavior()?.collapsible === true);
  protected readonly isHiddenForStudents = computed(
    () => this.behavior()?.hiddenInStudentView === true,
  );

  protected readonly collapsed = linkedSignal(
    () => !this.builderMode() && this.isCollapsible() && this.behavior()?.defaultCollapsed === true,
  );

  protected readonly offsets = computed(
    () =>
      this.context().model.blockOffsets.get(this.block().id ?? '') ?? {
        gapOffset: 0,
        translationOffset: 0,
        quizOffset: 0,
        trueFalseOffset: 0,
        categorizeIndex: 0,
        listeningOffset: 0,
        reviewListIndex: 0,
        missionCriteriaOffset: 0,
      },
  );

  protected readonly customIcon = computed<UiIconName | null>(() => {
    const raw = this.style()?.icon ?? this.block().icon;
    return raw && VALID_ICONS.has(raw) ? (raw as UiIconName) : null;
  });

  protected readonly accentTone = computed(
    () => this.style()?.accent ?? this.block().accent ?? 'primary',
  );

  protected readonly accentDotClass = computed(() => {
    switch (this.accentTone()) {
      case 'warm':
        return 'bg-[var(--color-accent-warm-text)]';
      case 'sky':
        return 'bg-[var(--color-info)]';
      case 'success':
        return 'bg-[var(--color-success)]';
      case 'rose':
        return 'bg-[var(--color-danger)]';
      default:
        return 'bg-[var(--color-primary)]';
    }
  });

  protected readonly accentTextClass = computed(() => {
    switch (this.accentTone()) {
      case 'warm':
        return 'text-[var(--color-accent-warm-text)]';
      case 'sky':
        return 'text-[var(--color-info)]';
      case 'success':
        return 'text-[var(--color-success)]';
      case 'rose':
        return 'text-[var(--color-danger)]';
      default:
        return 'text-[var(--color-primary)]';
    }
  });

  protected readonly wrapperClass = computed(() => {
    const parts: string[] = [];
    const surface = this.style()?.surface ?? 'default';
    const border = this.style()?.border ?? 'solid';
    const radius = this.style()?.radius ?? 'xl';
    const spacing = this.layout()?.spacing ?? 'normal';
    const align = this.layout()?.align ?? 'left';

    if (spacing === 'compact') parts.push('space-y-2.5');
    else if (spacing === 'relaxed') parts.push('space-y-6');
    else parts.push('space-y-4');

    if (align === 'center') parts.push('text-center');

    if (surface !== 'default' && surface !== 'transparent') {
      if (radius === 'md') parts.push('rounded-xl');
      else if (radius === '2xl') parts.push('rounded-3xl');
      else parts.push('rounded-2xl');

      if (spacing === 'compact') parts.push('p-3');
      else if (spacing === 'relaxed') parts.push('p-6');
      else parts.push('p-4');

      if (border === 'dashed') parts.push('border border-dashed');
      else if (border === 'solid') parts.push('border');

      if (surface === 'card') {
        parts.push('bg-[var(--color-surface-card)] border-[var(--color-border)] shadow-2xs');
      } else if (surface === 'subtle') {
        parts.push('bg-[var(--color-surface-canvas)] border-[var(--color-border)]');
      } else if (surface === 'tinted') {
        parts.push(this.tintedSurfaceClass());
      }
    } else if (border === 'dashed') {
      parts.push('rounded-2xl border border-dashed border-[var(--color-border)] p-4');
    }

    if (this.isHiddenForStudents() && this.builderMode()) {
      parts.push('opacity-60');
    }

    return parts.join(' ');
  });

  private tintedSurfaceClass(): string {
    switch (this.accentTone()) {
      case 'warm':
        return 'bg-[var(--color-accent-warm-soft)]/45 border-[var(--color-accent-warm-text)]/20';
      case 'sky':
        return 'bg-[var(--color-pastel-sky,var(--color-primary-soft))]/45 border-[var(--color-info)]/25';
      case 'success':
        return 'bg-[var(--color-success-soft)]/45 border-[var(--color-success)]/25';
      case 'rose':
        return 'bg-[var(--color-danger-soft)]/35 border-[var(--color-danger)]/25';
      default:
        return 'bg-[var(--color-pastel-lavender)] border-[var(--color-primary)]/20';
    }
  }

  protected readonly examplesVariant = computed<'grid-2' | 'grid-3' | 'list' | 'compact-chips'>(() => {
    const v = this.variant();
    if (v === 'grid-3' || v === 'list' || v === 'compact-chips') return v;
    return 'grid-2';
  });

  protected readonly practiceVariant = computed<'tabs' | 'stacked'>(() =>
    this.variant() === 'stacked' ? 'stacked' : 'tabs',
  );

  protected readonly quizVariant = computed<'cards' | 'compact'>(() =>
    this.variant() === 'compact' ? 'compact' : 'cards',
  );

  protected readonly reviewListVariant = computed<'two-column' | 'single-column'>(() =>
    this.variant() === 'single-column' ? 'single-column' : 'two-column',
  );

  protected readonly missionVariant = computed<'card' | 'banner'>(() =>
    this.variant() === 'banner' ? 'banner' : 'card',
  );

  protected readonly gamesVariant = computed<'tabs' | 'cards'>(() =>
    this.variant() === 'tabs' ? 'tabs' : 'cards',
  );

  protected readonly alphabetVariant = computed<'grid' | 'compact'>(() =>
    this.variant() === 'compact' ? 'compact' : 'grid',
  );

  protected readonly trueFalseVariant = computed<'cards' | 'grid-2'>(() =>
    this.variant() === 'grid-2' ? 'grid-2' : 'cards',
  );

  protected readonly hasAnyContent = computed(() => {
    const b = this.block();
    const k = this.kind();
    if (k === 'divider' || k === 'games') return true;
    return Boolean(
      b.notes.some((n) => n.trim().length > 0) ||
        b.callout?.title ||
        b.callout?.body ||
        b.media?.url ||
        (b.dialogue && b.dialogue.length > 0) ||
        (b.tables && b.tables.length > 0) ||
        (b.examples && b.examples.length > 0) ||
        (b.letters && b.letters.length > 0) ||
        (b.practice &&
          (b.practice.words.length > 0 ||
            b.practice.gaps.length > 0 ||
            b.practice.translations.length > 0)) ||
        (b.quiz && b.quiz.length > 0) ||
        (b.reviewList && b.reviewList.items.length > 0) ||
        (b.mission && (b.mission.title || b.mission.prompt || b.mission.criteria.length > 0)) ||
        (b.trueFalse && b.trueFalse.length > 0) ||
        (b.categorize && (b.categorize.categories.length > 0 || b.categorize.items.length > 0)) ||
        (b.listening && (b.listening.audioUrl || b.listening.transcript || b.listening.questions.length > 0)) ||
        (b.accordion && b.accordion.length > 0),
    );
  });

  protected partFrameClass(part: string): string {
    if (!this.builderMode()) return '';
    return this.selectedPart() === part
      ? 'group/part relative rounded-xl ring-2 ring-[var(--color-accent-warm-text)] ring-offset-2 ring-offset-[var(--color-surface-card)] transition-all'
      : 'group/part relative rounded-xl hover:ring-1 hover:ring-dashed hover:ring-[var(--color-accent-warm-text)]/70 transition-all cursor-pointer';
  }

  protected onSelectPart(part: string, event: Event): void {
    if (!this.builderMode()) return;
    event.stopPropagation();
    this.partSelect.emit(part);
  }

  protected calloutIcon(tone: string, custom?: string | null): UiIconName {
    if (custom && VALID_ICONS.has(custom)) return custom as UiIconName;
    switch (tone) {
      case 'culture':
        return 'globe';
      case 'warning':
        return 'alert-triangle';
      case 'grammar':
        return 'book-open';
      default:
        return 'lightbulb';
    }
  }

  protected calloutClasses(tone: string): string {
    const base =
      this.variant() === 'left-border'
        ? 'rounded-r-2xl border-l-4 border-y-0 border-r-0'
        : this.variant() === 'card'
          ? 'rounded-2xl border shadow-2xs'
          : 'rounded-2xl border';
    switch (tone) {
      case 'culture':
        return `${base} border-[var(--color-info)]/35 bg-[var(--color-pastel-sky,var(--color-primary-soft))]/55 text-[var(--color-text-primary)]`;
      case 'warning':
        return `${base} border-[var(--color-warning)]/45 bg-[var(--color-warning-soft)]/50 text-[var(--color-text-primary)]`;
      case 'grammar':
        return `${base} border-[var(--color-primary)]/35 bg-[var(--color-pastel-lavender)] text-[var(--color-text-primary)]`;
      default:
        return `${base} border-[var(--color-success)]/40 bg-[var(--color-success-soft)]/45 text-[var(--color-text-primary)]`;
    }
  }

  protected speakerInitials(speaker: string): string {
    const clean = (speaker || '?').trim();
    return clean.slice(0, 2).toUpperCase();
  }

  protected readingText(cell: string, table: HandbookTable, column: number): string {
    if (table.readingColumns != null) {
      if (!table.readingColumns.includes(column)) return '';
    } else {
      const header = table.headers[column]?.trim() ?? '';
      if (
        /^(Використання|Вимова|Голосна|День|Звук|Знак|Значення|Комбінація|Літери|Наголос|Особа|Переклад|Правило|Практика|Символ|Ситуація|Тема|Тип|Українська|Хто говорить|Category|Combination|Day|English|Function|Letter|Letters|Meaning|Note|Notes|Person|Practice|Pronunciation|Rule|Sign|Situation|Sound|Speaker|Stress|Symbol|Topic|Translation|Type|Ukrainian|Usage|Vowel)$/iu.test(
          header,
        )
      )
        return '';
    }
    const term = cell.split(/\s+[—–-]\s+(?=[^—–]*\p{Script=Cyrillic})/u, 1)[0].trim();
    if (!term || /^\[.*\]$|^\/.*\/$/u.test(term)) return '';
    return this.wordContextMenu.isTargetLanguageText(term, this.targetLanguage()) ? term : '';
  }
}
