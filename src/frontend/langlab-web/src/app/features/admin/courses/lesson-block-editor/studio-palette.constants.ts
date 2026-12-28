import { newActionId } from '../../../../core/api/action-id';
import {
  type HandbookAccentTone,
  type HandbookBlock,
  type HandbookBlockKind,
  type HandbookBlockVariant,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiIconName } from '../../../../shared/ui';

export type PaletteCategoryId = 'core' | 'speech-games' | 'media-layout' | 'exercises';

export interface PaletteBlockPreset {
  readonly kind: HandbookBlockKind;
  readonly category: PaletteCategoryId;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
  readonly toneClass: string;
  readonly keywords: readonly string[];
}

export interface StarterTemplatePreset {
  readonly id: string;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
  readonly category: PaletteCategoryId;
  readonly createBlocks: () => readonly HandbookBlock[];
}

export interface VariantOption {
  readonly value: HandbookBlockVariant;
  readonly labelKey: string;
}

export const PALETTE_CATEGORIES: readonly { readonly id: PaletteCategoryId; readonly labelKey: string }[] = [
  { id: 'core', labelKey: 'builder.catCore' },
  { id: 'speech-games', labelKey: 'builder.catSpeechGames' },
  { id: 'media-layout', labelKey: 'builder.catMediaLayout' },
  { id: 'exercises', labelKey: 'builder.catExercises' },
];

export const STUDIO_BLOCK_PALETTE: readonly PaletteBlockPreset[] = [
  {
    kind: 'theory',
    category: 'core',
    labelKey: 'studio.blockTheory',
    descKey: 'studio.blockTheoryDesc',
    icon: 'book-open',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
    keywords: ['theory', 'text', 'rule', 'notes', 'теорія', 'правило', 'текст'],
  },
  {
    kind: 'vocabulary',
    category: 'core',
    labelKey: 'studio.blockVocabulary',
    descKey: 'studio.blockVocabularyDesc',
    icon: 'sparkles',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
    keywords: ['vocabulary', 'words', 'phrases', 'examples', 'словник', 'слова', 'фрази'],
  },
  {
    kind: 'grammar-table',
    category: 'core',
    labelKey: 'studio.blockGrammarTable',
    descKey: 'studio.blockGrammarTableDesc',
    icon: 'layers',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
    keywords: ['grammar', 'table', 'conjugation', 'граматика', 'таблиця', 'відмінювання'],
  },
  {
    kind: 'callout',
    category: 'core',
    labelKey: 'studio.blockCallout',
    descKey: 'studio.blockCalloutDesc',
    icon: 'lightbulb',
    toneClass: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
    keywords: ['callout', 'tip', 'note', 'culture', 'warning', 'порада', 'культура', 'увага'],
  },
  {
    kind: 'accordion',
    category: 'core',
    labelKey: 'builder.blockAccordion',
    descKey: 'builder.blockAccordionDesc',
    icon: 'list',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
    keywords: ['accordion', 'faq', 'cheatsheet', 'expand', 'акордеон', 'шпаргалка', 'питання'],
  },
  {
    kind: 'dialogue',
    category: 'speech-games',
    labelKey: 'studio.blockDialogue',
    descKey: 'studio.blockDialogueDesc',
    icon: 'message',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
    keywords: ['dialogue', 'conversation', 'roleplay', 'chat', 'діалог', 'розмова'],
  },
  {
    kind: 'pronunciation',
    category: 'speech-games',
    labelKey: 'studio.blockPronunciation',
    descKey: 'studio.blockPronunciationDesc',
    icon: 'volume',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
    keywords: ['pronunciation', 'phonetics', 'ipa', 'audio', 'вимова', 'фонетика'],
  },
  {
    kind: 'alphabet',
    category: 'speech-games',
    labelKey: 'studio.blockAlphabet',
    descKey: 'studio.blockAlphabetDesc',
    icon: 'globe',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
    keywords: ['alphabet', 'letters', 'sounds', 'алфавіт', 'літери', 'звуки'],
  },
  {
    kind: 'games',
    category: 'speech-games',
    labelKey: 'builder.blockGames',
    descKey: 'builder.blockGamesDesc',
    icon: 'award',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
    keywords: ['games', 'flashcards', 'match', 'sentence', 'ігри', 'картки', 'тренажер'],
  },
  {
    kind: 'listening',
    category: 'speech-games',
    labelKey: 'builder.blockListening',
    descKey: 'builder.blockListeningDesc',
    icon: 'play',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
    keywords: ['listening', 'audio', 'comprehension', 'transcript', 'аудіо', 'слухання', 'диктант'],
  },
  {
    kind: 'media',
    category: 'media-layout',
    labelKey: 'studio.blockMedia',
    descKey: 'studio.blockMediaDesc',
    icon: 'image',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
    keywords: ['media', 'image', 'photo', 'audio', 'video', 'медіа', 'зображення', 'відео'],
  },
  {
    kind: 'divider',
    category: 'media-layout',
    labelKey: 'builder.blockDivider',
    descKey: 'builder.blockDividerDesc',
    icon: 'sliders',
    toneClass: 'bg-[var(--color-surface-canvas)] text-[var(--color-text-secondary)]',
    keywords: ['divider', 'separator', 'spacer', 'line', 'розділювач', 'відступ'],
  },
  {
    kind: 'practice',
    category: 'exercises',
    labelKey: 'builder.blockPractice',
    descKey: 'builder.blockPracticeDesc',
    icon: 'target',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
    keywords: ['practice', 'exercise', 'gaps', 'translation', 'практика', 'вправи', 'пропуски'],
  },
  {
    kind: 'quiz',
    category: 'exercises',
    labelKey: 'builder.blockQuiz',
    descKey: 'builder.blockQuizDesc',
    icon: 'check-circle',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
    keywords: ['quiz', 'test', 'check', 'questions', 'квіз', 'тест', 'перевірка'],
  },
  {
    kind: 'true-false',
    category: 'exercises',
    labelKey: 'builder.blockTrueFalse',
    descKey: 'builder.blockTrueFalseDesc',
    icon: 'bolt',
    toneClass: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
    keywords: ['true', 'false', 'blitz', 'myth', 'правда', 'міф', 'бліц'],
  },
  {
    kind: 'categorize',
    category: 'exercises',
    labelKey: 'builder.blockCategorize',
    descKey: 'builder.blockCategorizeDesc',
    icon: 'layout-grid',
    toneClass: 'bg-[var(--color-sky-soft)] text-[var(--color-sky)]',
    keywords: ['categorize', 'sort', 'buckets', 'group', 'сортування', 'категорії', 'групи'],
  },
  {
    kind: 'review-list',
    category: 'exercises',
    labelKey: 'builder.blockReviewList',
    descKey: 'builder.blockReviewListDesc',
    icon: 'file-text',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
    keywords: ['review', 'checklist', 'summary', 'words', 'повторення', 'чеклист'],
  },
  {
    kind: 'mission',
    category: 'exercises',
    labelKey: 'builder.blockMission',
    descKey: 'builder.blockMissionDesc',
    icon: 'rocket',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
    keywords: ['mission', 'writing', 'task', 'assignment', 'місія', 'завдання', 'письмо'],
  },
];

export const BUILT_IN_STARTER_TEMPLATES: readonly StarterTemplatePreset[] = [
  {
    id: 'tpl-grammar-pack',
    labelKey: 'builder.tplGrammarPack',
    descKey: 'builder.tplGrammarPackDesc',
    icon: 'layers',
    category: 'core',
    createBlocks: () => [
      {
        id: newActionId(),
        kind: 'theory',
        title: 'Grammar Rule',
        notes: ['Explain the core rule in 1–2 concise sentences.'],
      },
      {
        id: newActionId(),
        kind: 'grammar-table',
        title: 'Conjugation / Pattern',
        notes: [],
        tables: [{ headers: ['Form', 'Example', 'Translation'], rows: [['yo', 'hablo', 'I speak']] }],
      },
      {
        id: newActionId(),
        kind: 'vocabulary',
        title: 'Key Examples',
        notes: [],
        examples: [
          { target: '¡Hola! ¿Cómo estás?', translation: 'Hello! How are you?' },
          { target: 'Muy bien, gracias.', translation: 'Very well, thank you.' },
        ],
      },
    ],
  },
  {
    id: 'tpl-dialogue-pack',
    labelKey: 'builder.tplDialoguePack',
    descKey: 'builder.tplDialoguePackDesc',
    icon: 'message',
    category: 'speech-games',
    createBlocks: () => [
      {
        id: newActionId(),
        kind: 'dialogue',
        title: 'Mini-Dialogue',
        notes: [],
        dialogue: [
          { speaker: 'Ana', target: '¡Buenos días! Un café, por favor.', translation: 'Good morning! A coffee, please.' },
          { speaker: 'Camarero', target: '¡Claro! ¿Con leche o solo?', translation: 'Of course! With milk or black?' },
        ],
      },
      {
        id: newActionId(),
        kind: 'vocabulary',
        title: 'Useful Phrases',
        notes: [],
        layout: { variant: 'compact-chips' },
        examples: [
          { target: 'Por favor', translation: 'Please' },
          { target: 'Con leche', translation: 'With milk' },
        ],
      },
    ],
  },
  {
    id: 'tpl-visual-spotlight',
    labelKey: 'builder.tplVisualSpotlight',
    descKey: 'builder.tplVisualSpotlightDesc',
    icon: 'image',
    category: 'media-layout',
    createBlocks: () => [
      {
        id: newActionId(),
        kind: 'media',
        title: 'Scene & Context',
        layout: { variant: 'split-left' },
        notes: ['Describe the cultural situation or vocabulary scene beside the illustration.'],
        media: { mediaKind: 'image', url: '', caption: '', altText: '' },
      },
    ],
  },
  {
    id: 'tpl-check-in',
    labelKey: 'builder.tplCheckIn',
    descKey: 'builder.tplCheckInDesc',
    icon: 'check-circle',
    category: 'exercises',
    createBlocks: () => [
      {
        id: newActionId(),
        kind: 'practice',
        title: 'Quick Practice',
        notes: [],
        practice: {
          words: ['¡Hola!', 'Gracias'],
          gaps: [{ prompt: '¡___ días!', solution: 'Buenos' }],
          translations: [],
        },
      },
      {
        id: newActionId(),
        kind: 'quiz',
        title: 'Checkpoint Quiz',
        notes: [],
        quiz: [{ prompt: 'How do you say "Thank you"?', options: ['Gracias', 'Adiós', 'Hola'], answer: 0, why: 'Gracias means Thank you.' }],
      },
    ],
  },
];

export const VARIANT_OPTIONS_BY_KIND: Record<HandbookBlockKind, readonly VariantOption[]> = {
  theory: [
    { value: 'card', labelKey: 'builder.varCard' },
    { value: 'two-column', labelKey: 'builder.varTwoCol' },
    { value: 'minimal', labelKey: 'builder.varMinimal' },
  ],
  pronunciation: [
    { value: 'card', labelKey: 'builder.varCard' },
    { value: 'grid-2', labelKey: 'builder.varGrid2' },
    { value: 'minimal', labelKey: 'builder.varMinimal' },
  ],
  vocabulary: [
    { value: 'grid-2', labelKey: 'builder.varGrid2' },
    { value: 'grid-3', labelKey: 'builder.varGrid3' },
    { value: 'list', labelKey: 'builder.varList' },
    { value: 'compact-chips', labelKey: 'builder.varChips' },
  ],
  'grammar-table': [
    { value: 'striped', labelKey: 'builder.varStriped' },
    { value: 'compact', labelKey: 'builder.varCompact' },
    { value: 'cards', labelKey: 'builder.varCards' },
  ],
  dialogue: [
    { value: 'chat-bubbles', labelKey: 'builder.varBubbles' },
    { value: 'script-list', labelKey: 'builder.varScript' },
    { value: 'compact', labelKey: 'builder.varCompact' },
  ],
  callout: [
    { value: 'banner', labelKey: 'builder.varBanner' },
    { value: 'left-border', labelKey: 'builder.varLeftBorder' },
    { value: 'card', labelKey: 'builder.varCard' },
  ],
  media: [
    { value: 'top', labelKey: 'builder.varTop' },
    { value: 'split-left', labelKey: 'builder.varSplitLeft' },
    { value: 'split-right', labelKey: 'builder.varSplitRight' },
    { value: 'banner', labelKey: 'builder.varBanner' },
  ],
  alphabet: [
    { value: 'grid', labelKey: 'builder.varGrid' },
    { value: 'compact', labelKey: 'builder.varCompact' },
  ],
  games: [
    { value: 'cards', labelKey: 'builder.varStacked' },
    { value: 'tabs', labelKey: 'builder.varGrid2' },
  ],
  practice: [
    { value: 'tabs', labelKey: 'builder.varTabs' },
    { value: 'stacked', labelKey: 'builder.varStacked' },
  ],
  quiz: [
    { value: 'cards', labelKey: 'builder.varCards' },
    { value: 'compact', labelKey: 'builder.varCompact' },
  ],
  'review-list': [
    { value: 'two-column', labelKey: 'builder.varTwoCol' },
    { value: 'single-column', labelKey: 'builder.varSingleCol' },
  ],
  mission: [
    { value: 'card', labelKey: 'builder.varCard' },
    { value: 'banner', labelKey: 'builder.varBanner' },
  ],
  'true-false': [
    { value: 'cards', labelKey: 'builder.varCards' },
    { value: 'grid-2', labelKey: 'builder.varGrid2' },
  ],
  categorize: [{ value: 'cards', labelKey: 'builder.varCards' }],
  listening: [{ value: 'card', labelKey: 'builder.varCard' }],
  accordion: [{ value: 'cards', labelKey: 'builder.varCards' }],
  divider: [
    { value: 'line', labelKey: 'builder.varLine' },
    { value: 'label', labelKey: 'builder.varLabel' },
    { value: 'spacer', labelKey: 'builder.varSpacer' },
  ],
  custom: [
    { value: 'card', labelKey: 'builder.varCard' },
    { value: 'minimal', labelKey: 'builder.varMinimal' },
  ],
};

export const INSPECTOR_ICON_CHOICES: readonly UiIconName[] = [
  'book-open', 'sparkles', 'layers', 'message', 'lightbulb', 'image', 'volume',
  'globe', 'target', 'check-circle', 'file-text', 'rocket', 'award', 'compass', 'alert-triangle',
];

export const ACCENT_SWATCHES: readonly { readonly value: HandbookAccentTone; readonly labelKey: string; readonly dotClass: string }[] = [
  { value: 'primary', labelKey: 'builder.accentPrimary', dotClass: 'bg-[var(--color-primary)]' },
  { value: 'warm', labelKey: 'builder.accentWarm', dotClass: 'bg-[var(--color-accent-warm-text)]' },
  { value: 'sky', labelKey: 'builder.accentSky', dotClass: 'bg-[var(--color-info)]' },
  { value: 'success', labelKey: 'builder.accentSuccess', dotClass: 'bg-[var(--color-success)]' },
  { value: 'rose', labelKey: 'builder.accentRose', dotClass: 'bg-[var(--color-danger)]' },
];

export function blockKindIcon(kind: HandbookBlockKind): UiIconName {
  return STUDIO_BLOCK_PALETTE.find((p) => p.kind === kind)?.icon ?? 'layers';
}

export function blockKindLabelKey(kind: HandbookBlockKind): string {
  return STUDIO_BLOCK_PALETTE.find((p) => p.kind === kind)?.labelKey ?? 'studio.blockCustom';
}
