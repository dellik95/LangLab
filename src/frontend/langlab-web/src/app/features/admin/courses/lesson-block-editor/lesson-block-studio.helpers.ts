import { newActionId } from '../../../../core/api/action-id';
import {
  detectBlockKind,
  LESSON_SCHEMA_V2,
  normalizeHandbookDocument,
  type HandbookAccordionItem,
  type HandbookAccentTone,
  type HandbookAlphabetLetter,
  type HandbookBlock,
  type HandbookBlockBehavior,
  type HandbookBlockKind,
  type HandbookBlockLayout,
  type HandbookBlockStyle,
  type HandbookBlockVariant,
  type HandbookCallout,
  type HandbookCategorizeData,
  type HandbookDialogueLine,
  type HandbookDivider,
  type HandbookDocument,
  type HandbookExample,
  type HandbookGamesConfig,
  type HandbookHeroLayout,
  type HandbookListeningData,
  type HandbookMedia,
  type HandbookMission,
  type HandbookPractice,
  type HandbookQuizQuestion,
  type HandbookReviewList,
  type HandbookSectionLayout,
  type HandbookTable,
  type HandbookTrueFalseItem,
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

export function createDefaultAlphabetLetters(): readonly HandbookAlphabetLetter[] {
  return [{ letter: 'A', name: 'a', word: 'amigo', translation: 'friend', note: '' }];
}

export function createDefaultBlock(kind: HandbookBlockKind): HandbookBlock {
  const base: HandbookBlock = { id: newActionId(), kind, title: '', notes: [] };
  switch (kind) {
    case 'theory':
      return { ...base, notes: [''] };
    case 'vocabulary':
      return { ...base, examples: [{ target: '', translation: '' }] };
    case 'pronunciation':
      return { ...base, notes: [''], examples: [{ target: '', translation: '', phonetics: '', ipa: '' }] };
    case 'grammar-table':
      return { ...base, tables: [{ headers: ['', ''], rows: [['', '']] }] };
    case 'dialogue':
      return { ...base, dialogue: [{ speaker: '', target: '', translation: '' }] };
    case 'callout':
      return { ...base, callout: { tone: 'tip', title: '', body: '' } };
    case 'media':
      return { ...base, media: { mediaKind: 'image', url: '', caption: '', altText: '' } };
    case 'alphabet':
      return { ...base, letters: createDefaultAlphabetLetters().map((l) => ({ ...l })) };
    case 'games':
      return {
        ...base,
        games: {
          showFlashcards: true,
          showWordMatch: true,
          showSentenceBuilder: true,
          showListeningQuiz: true,
          showWordScramble: true,
        },
      };
    case 'practice':
      return {
        ...base,
        practice: {
          words: [],
          gaps: [{ prompt: '', solution: '' }],
          translations: [],
        },
      };
    case 'quiz':
      return {
        ...base,
        quiz: [{ prompt: '', options: ['', '', ''], answer: 0, why: '' }],
      };
    case 'review-list':
      return {
        ...base,
        reviewList: { title: '', items: [{ term: '', meaning: '' }] },
      };
    case 'mission':
      return {
        ...base,
        mission: { title: '', prompt: '', criteria: [''] },
      };
    case 'true-false':
      return {
        ...base,
        trueFalse: [{ statement: '', isTrue: true, explanation: '' }],
      };
    case 'categorize':
      return {
        ...base,
        categorize: {
          instruction: '',
          categories: ['A', 'B'],
          items: [
            { text: '', categoryIndex: 0 },
            { text: '', categoryIndex: 1 },
          ],
        },
      };
    case 'listening':
      return {
        ...base,
        listening: {
          audioUrl: '',
          transcript: '',
          translation: '',
          questions: [{ prompt: '', options: ['', '', ''], answer: 0, why: '' }],
        },
      };
    case 'accordion':
      return {
        ...base,
        accordion: [{ title: '', body: '', icon: 'lightbulb' }],
      };
    case 'divider':
      return { ...base, divider: { label: '' } };
    default:
      return base;
  }
}

export function createEmptyHandbookDocument(title = ''): HandbookDocument {
  return {
    schema: LESSON_SCHEMA_V2,
    location: '',
    heroImageUrl: null,
    heroLayout: { variant: 'split', showSummaryBanner: true },
    estimatedMinutes: 15,
    xpReward: 60,
    objectives: [],
    sections: [
      {
        id: newActionId(),
        label: '01',
        title,
        description: '',
        layout: { columns: 1, spacing: 'normal', surface: 'card', showNumber: true, collapsible: true },
        blocks: [createDefaultBlock('theory')],
      },
    ],
    practice: null,
    quiz: [],
    reviewLists: [],
    mission: null,
  };
}

export interface EditableHandbookBlock {
  id: string;
  kind: HandbookBlockKind;
  title: string;
  layout: {
    variant: HandbookBlockVariant;
    colSpan: 1 | 2 | 3 | 'full';
    spacing: 'compact' | 'normal' | 'relaxed';
    align: 'left' | 'center';
    showTitle: boolean;
  };
  style: {
    surface: 'default' | 'card' | 'subtle' | 'tinted' | 'transparent';
    accent: HandbookAccentTone;
    border: 'solid' | 'dashed' | 'none';
    radius: 'md' | 'xl' | '2xl';
    icon: string | null;
  };
  behavior: {
    collapsible: boolean;
    defaultCollapsed: boolean;
    showPhonetics: boolean;
    showTranslations: boolean;
    revealTranslationsOnClick: boolean;
    showAudio: boolean;
    interactiveWords: boolean;
    hiddenInStudentView: boolean;
  };
  notes: string[];
  tables: { headers: string[]; rows: string[][]; readingColumns?: number[] | null }[];
  examples: { target: string; translation: string; phonetics: string; ipa: string }[];
  dialogue: { speaker: string; target: string; translation: string; note: string }[];
  callout: { tone: HandbookCallout['tone']; icon: string | null; title: string; body: string } | null;
  media: { mediaKind: HandbookMedia['mediaKind']; url: string; caption: string; altText: string } | null;
  letters: { letter: string; name: string; word: string; translation: string; note: string }[];
  games: {
    showFlashcards: boolean;
    showWordMatch: boolean;
    showSentenceBuilder: boolean;
    showListeningQuiz: boolean;
    showWordScramble: boolean;
  } | null;
  practice: {
    words: string[];
    gaps: { prompt: string; solution: string; hint?: string | null; explanation?: string | null; accepted?: string[] | null }[];
    translations: { prompt: string; solution: string; hint?: string | null; explanation?: string | null; accepted?: string[] | null }[];
  } | null;
  quiz: { id?: string; prompt: string; options: string[]; answer: number; why: string }[];
  reviewList: { title: string; items: { term: string; meaning: string }[] } | null;
  mission: { title: string; prompt: string; criteria: string[] } | null;
  trueFalse: { statement: string; isTrue: boolean; explanation: string }[];
  categorize: { instruction: string; categories: string[]; items: { text: string; categoryIndex: number }[] } | null;
  listening: {
    audioUrl: string;
    transcript: string;
    translation: string;
    questions: { id?: string; prompt: string; options: string[]; answer: number; why: string }[];
  } | null;
  accordion: { title: string; body: string; icon: string | null }[];
  divider: { label: string } | null;
}

export interface EditableHandbookSection {
  id: string;
  label: string;
  title: string;
  description: string;
  layout: {
    columns: 1 | 2 | 3;
    spacing: 'compact' | 'normal' | 'relaxed';
    surface: 'card' | 'flat' | 'highlighted';
    showNumber: boolean;
    collapsible: boolean;
    defaultCollapsed: boolean;
  };
  blocks: EditableHandbookBlock[];
}

export interface EditableHandbookDocument {
  schema: string;
  location: string;
  heroImageUrl: string | null;
  heroLayout: {
    variant: 'split' | 'banner' | 'minimal';
    showSummaryBanner: boolean;
  };
  estimatedMinutes: number;
  xpReward: number;
  objectives: string[];
  sections: EditableHandbookSection[];
  localizations?: HandbookDocument['localizations'];
}

export function cloneEditableBlock(b: HandbookBlock): EditableHandbookBlock {
  const kind = detectBlockKind(b);
  const defaultVariant = VARIANT_OPTIONS_BY_KIND[kind]?.[0]?.value ?? 'default';
  const layout: HandbookBlockLayout | null | undefined = b.layout;
  const style: HandbookBlockStyle | null | undefined = b.style;
  const behavior: HandbookBlockBehavior | null | undefined = b.behavior;
  return {
    id: b.id?.trim() || newActionId(),
    kind,
    title: b.title || '',
    layout: {
      variant: layout?.variant ?? defaultVariant,
      colSpan: layout?.colSpan ?? 'full',
      spacing: layout?.spacing ?? 'normal',
      align: layout?.align ?? 'left',
      showTitle: layout?.showTitle !== false,
    },
    style: {
      surface: style?.surface ?? 'default',
      accent: style?.accent ?? b.accent ?? 'primary',
      border: style?.border ?? 'solid',
      radius: style?.radius ?? 'xl',
      icon: style?.icon ?? b.icon ?? null,
    },
    behavior: {
      collapsible: behavior?.collapsible === true,
      defaultCollapsed: behavior?.defaultCollapsed === true,
      showPhonetics: behavior?.showPhonetics !== false,
      showTranslations: behavior?.showTranslations !== false,
      revealTranslationsOnClick: behavior?.revealTranslationsOnClick === true,
      showAudio: behavior?.showAudio !== false,
      interactiveWords: behavior?.interactiveWords !== false,
      hiddenInStudentView: behavior?.hiddenInStudentView === true,
    },
    notes: [...(b.notes ?? [])],
    tables: (b.tables ?? []).map((t: HandbookTable) => ({
      headers: [...t.headers],
      rows: t.rows.map((r) => [...r]),
      readingColumns: t.readingColumns ? [...t.readingColumns] : null,
    })),
    examples: (b.examples ?? []).map((e: HandbookExample) => ({
      target: e.target ?? '',
      translation: e.translation ?? '',
      phonetics: e.phonetics ?? '',
      ipa: e.ipa ?? '',
    })),
    dialogue: (b.dialogue ?? []).map((d: HandbookDialogueLine) => ({
      speaker: d.speaker ?? '',
      target: d.target ?? '',
      translation: d.translation ?? '',
      note: d.note ?? '',
    })),
    callout: b.callout
      ? {
          tone: b.callout.tone ?? 'tip',
          icon: b.callout.icon ?? null,
          title: b.callout.title ?? '',
          body: b.callout.body ?? '',
        }
      : null,
    media: b.media
      ? {
          mediaKind: b.media.mediaKind ?? 'image',
          url: b.media.url ?? '',
          caption: b.media.caption ?? '',
          altText: b.media.altText ?? '',
        }
      : null,
    letters: (b.letters ?? []).map((l) => ({
      letter: l.letter ?? '',
      name: l.name ?? '',
      word: l.word ?? '',
      translation: l.translation ?? '',
      note: l.note ?? '',
    })),
    games:
      kind === 'games' || b.games
        ? {
            showFlashcards: (b.games as HandbookGamesConfig | null)?.showFlashcards !== false,
            showWordMatch: (b.games as HandbookGamesConfig | null)?.showWordMatch !== false,
            showSentenceBuilder: (b.games as HandbookGamesConfig | null)?.showSentenceBuilder !== false,
            showListeningQuiz: (b.games as HandbookGamesConfig | null)?.showListeningQuiz !== false,
            showWordScramble: (b.games as HandbookGamesConfig | null)?.showWordScramble !== false,
          }
        : null,
    practice:
      kind === 'practice' || b.practice
        ? {
            words: [...((b.practice as HandbookPractice | null)?.words ?? [])],
            gaps: ((b.practice as HandbookPractice | null)?.gaps ?? []).map((g) => ({
              prompt: g.prompt ?? '',
              solution: g.solution ?? '',
              hint: g.hint ?? null,
              explanation: g.explanation ?? null,
              accepted: g.accepted ? [...g.accepted] : null,
            })),
            translations: ((b.practice as HandbookPractice | null)?.translations ?? []).map((t) => ({
              prompt: t.prompt ?? '',
              solution: t.solution ?? '',
              hint: t.hint ?? null,
              explanation: t.explanation ?? null,
              accepted: t.accepted ? [...t.accepted] : null,
            })),
          }
        : null,
    quiz: (b.quiz ?? []).map((q: HandbookQuizQuestion) => ({
      id: q.id,
      prompt: q.prompt ?? '',
      options: [...(q.options ?? ['', '', ''])],
      answer: q.answer ?? 0,
      why: q.why ?? '',
    })),
    reviewList:
      kind === 'review-list' || b.reviewList
        ? {
            title: (b.reviewList as HandbookReviewList | null)?.title ?? b.title ?? '',
            items: ((b.reviewList as HandbookReviewList | null)?.items ?? []).map((it) => ({
              term: it.term ?? '',
              meaning: it.meaning ?? '',
            })),
          }
        : null,
    mission:
      kind === 'mission' || b.mission
        ? {
            title: (b.mission as HandbookMission | null)?.title ?? b.title ?? '',
            prompt: (b.mission as HandbookMission | null)?.prompt ?? '',
            criteria: [...((b.mission as HandbookMission | null)?.criteria ?? [])],
          }
        : null,
    trueFalse: (b.trueFalse ?? []).map((tf: HandbookTrueFalseItem) => ({
      statement: tf.statement ?? '',
      isTrue: tf.isTrue !== false,
      explanation: tf.explanation ?? '',
    })),
    categorize:
      kind === 'categorize' || b.categorize
        ? {
            instruction: (b.categorize as HandbookCategorizeData | null)?.instruction ?? '',
            categories: [...((b.categorize as HandbookCategorizeData | null)?.categories ?? ['A', 'B'])],
            items: ((b.categorize as HandbookCategorizeData | null)?.items ?? []).map((it) => ({
              text: it.text ?? '',
              categoryIndex: it.categoryIndex ?? 0,
            })),
          }
        : null,
    listening:
      kind === 'listening' || b.listening
        ? {
            audioUrl: (b.listening as HandbookListeningData | null)?.audioUrl ?? '',
            transcript: (b.listening as HandbookListeningData | null)?.transcript ?? '',
            translation: (b.listening as HandbookListeningData | null)?.translation ?? '',
            questions: ((b.listening as HandbookListeningData | null)?.questions ?? []).map((q) => ({
              id: q.id,
              prompt: q.prompt ?? '',
              options: [...(q.options ?? ['', '', ''])],
              answer: q.answer ?? 0,
              why: q.why ?? '',
            })),
          }
        : null,
    accordion: (b.accordion ?? []).map((acc: HandbookAccordionItem) => ({
      title: acc.title ?? '',
      body: acc.body ?? '',
      icon: acc.icon ?? null,
    })),
    divider:
      kind === 'divider' || b.divider
        ? { label: (b.divider as HandbookDivider | null)?.label ?? '' }
        : null,
  };
}

export function cloneHandbookEditable(raw: HandbookDocument): EditableHandbookDocument {
  const doc = normalizeHandbookDocument(raw);
  const heroLayout: HandbookHeroLayout | null | undefined = doc.heroLayout;
  return {
    schema: LESSON_SCHEMA_V2,
    location: doc.location || '',
    heroImageUrl: doc.heroImageUrl ?? null,
    heroLayout: {
      variant: heroLayout?.variant ?? 'split',
      showSummaryBanner: heroLayout?.showSummaryBanner !== false,
    },
    estimatedMinutes: doc.estimatedMinutes || 15,
    xpReward: doc.xpReward || 60,
    objectives: [...(doc.objectives ?? [])],
    sections: (doc.sections ?? []).map((sec, sIdx) => {
      const sl: HandbookSectionLayout | null | undefined = sec.layout;
      return {
        id: sec.id || newActionId(),
        label: sec.label || String(sIdx + 1).padStart(2, '0'),
        title: sec.title || '',
        description: sec.description || '',
        layout: {
          columns: sl?.columns ?? 1,
          spacing: sl?.spacing ?? 'normal',
          surface: sl?.surface ?? 'card',
          showNumber: sl?.showNumber !== false,
          collapsible: sl?.collapsible !== false,
          defaultCollapsed: sl?.defaultCollapsed === true,
        },
        blocks: (sec.blocks ?? []).map(cloneEditableBlock),
      };
    }),
    localizations: doc.localizations ?? null,
  };
}
