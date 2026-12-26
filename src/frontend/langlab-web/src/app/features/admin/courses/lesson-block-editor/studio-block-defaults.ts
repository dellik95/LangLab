import { newActionId } from '../../../../core/api/action-id';
import {
  LESSON_SCHEMA_V2,
  type HandbookAlphabetLetter,
  type HandbookBlock,
  type HandbookBlockKind,
  type HandbookDocument,
} from '../../../../shared/ui/lesson-handbook/handbook.models';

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
