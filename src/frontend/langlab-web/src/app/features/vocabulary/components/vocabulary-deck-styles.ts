import { VocabularyDeckColor } from '../../../core/vocabulary/vocabulary.models';
import { UiIconName } from '../../../shared/ui';

export interface DeckColorStyle {
  readonly value: VocabularyDeckColor;
  readonly dotClass: string;
  readonly barClass: string;
  readonly iconBgClass: string;
}

export const VOCAB_DECK_COLORS: readonly DeckColorStyle[] = [
  {
    value: 'primary',
    dotClass: 'bg-[var(--color-primary)]',
    barClass: 'bg-[var(--color-primary)]',
    iconBgClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]',
  },
  {
    value: 'warm',
    dotClass: 'bg-[var(--color-accent-warm)]',
    barClass: 'bg-[var(--color-accent-warm)]',
    iconBgClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  },
  {
    value: 'sky',
    dotClass: 'bg-[var(--color-info)]',
    barClass: 'bg-[var(--color-info)]',
    iconBgClass: 'bg-[var(--color-pastel-sky)] text-[var(--color-info)]',
  },
  {
    value: 'success',
    dotClass: 'bg-[var(--color-success)]',
    barClass: 'bg-[var(--color-success)]',
    iconBgClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  },
  {
    value: 'rose',
    dotClass: 'bg-[var(--color-danger)]',
    barClass: 'bg-[var(--color-danger)]',
    iconBgClass: 'bg-[var(--color-danger-soft)] text-[var(--color-danger)]',
  },
  {
    value: 'violet',
    dotClass: 'bg-violet-500',
    barClass: 'bg-violet-500',
    iconBgClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
  },
];

export const VOCAB_DECK_ICONS: readonly UiIconName[] = [
  'book-open',
  'sparkles',
  'globe',
  'flame',
  'award',
  'compass',
  'target',
  'rocket',
  'layers',
  'message',
  'trophy',
  'map',
];

const ICON_SET = new Set<string>(VOCAB_DECK_ICONS);

export function deckColorStyle(color: string | null | undefined): DeckColorStyle {
  return VOCAB_DECK_COLORS.find((c) => c.value === color) ?? VOCAB_DECK_COLORS[0];
}

export function deckIconName(icon: string | null | undefined): UiIconName {
  return icon && ICON_SET.has(icon) ? (icon as UiIconName) : 'book-open';
}
