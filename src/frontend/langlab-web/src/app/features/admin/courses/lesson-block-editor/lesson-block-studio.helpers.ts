import {
  HandbookAlphabetLetter,
  HandbookBlock,
  HandbookBlockKind,
  HandbookCallout,
  HandbookDialogueLine,
  HandbookDocument,
  HandbookExample,
  HandbookMedia,
  HandbookMission,
  HandbookPractice,
  HandbookQuizQuestion,
  HandbookReviewList,
  HandbookSection,
  HandbookTable,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiIconName } from '../../../../shared/ui';

export interface PaletteBlockPreset {
  readonly kind: HandbookBlockKind;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
  readonly toneClass: string;
}

export const STUDIO_BLOCK_PALETTE: readonly PaletteBlockPreset[] = [
  {
    kind: 'theory',
    labelKey: 'studio.blockTheory',
    descKey: 'studio.blockTheoryDesc',
    icon: 'book-open',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  },
  {
    kind: 'vocabulary',
    labelKey: 'studio.blockVocabulary',
    descKey: 'studio.blockVocabularyDesc',
    icon: 'sparkles',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  },
  {
    kind: 'grammar-table',
    labelKey: 'studio.blockGrammarTable',
    descKey: 'studio.blockGrammarTableDesc',
    icon: 'layers',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
  },
  {
    kind: 'dialogue',
    labelKey: 'studio.blockDialogue',
    descKey: 'studio.blockDialogueDesc',
    icon: 'message',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  },
  {
    kind: 'callout',
    labelKey: 'studio.blockCallout',
    descKey: 'studio.blockCalloutDesc',
    icon: 'lightbulb',
    toneClass: 'bg-[var(--color-warning-soft)] text-[var(--color-warning)]',
  },
  {
    kind: 'media',
    labelKey: 'studio.blockMedia',
    descKey: 'studio.blockMediaDesc',
    icon: 'image',
    toneClass: 'bg-[var(--color-primary-soft)] text-[var(--color-primary)]',
  },
  {
    kind: 'pronunciation',
    labelKey: 'studio.blockPronunciation',
    descKey: 'studio.blockPronunciationDesc',
    icon: 'play',
    toneClass: 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]',
  },
  {
    kind: 'alphabet',
    labelKey: 'studio.blockAlphabet',
    descKey: 'studio.blockAlphabetDesc',
    icon: 'globe',
    toneClass: 'bg-[var(--color-success-soft)] text-[var(--color-success)]',
  },
  {
    kind: 'custom',
    labelKey: 'studio.blockCustom',
    descKey: 'studio.blockCustomDesc',
    icon: 'sliders',
    toneClass: 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary)]',
  },
];

export function detectBlockKind(block: HandbookBlock): HandbookBlockKind {
  if (block.kind) return block.kind;
  if (block.dialogue && block.dialogue.length > 0) return 'dialogue';
  if (block.callout) return 'callout';
  if (block.media) return 'media';
  if (block.tables && block.tables.length > 0) return 'grammar-table';
  if (block.examples && block.examples.length > 0) return 'vocabulary';
  return 'theory';
}

export function blockKindIcon(kind: HandbookBlockKind): UiIconName {
  return STUDIO_BLOCK_PALETTE.find((p) => p.kind === kind)?.icon ?? 'layers';
}

export function createBlockUid(): string {
  return `blk-${Math.random().toString(36).slice(2, 9)}`;
}

export function createDefaultBlock(kind: HandbookBlockKind): HandbookBlock {
  const id = createBlockUid();
  switch (kind) {
    case 'vocabulary':
      return {
        id,
        kind: 'vocabulary',
        title: 'Ключові слова та фрази',
        notes: ['Прослухайте озвучення та повторіть уголос.'],
        examples: [
          { target: '¡Hola! ¿Qué tal?', translation: 'Привіт! Як справи?', phonetics: 'ола, ке таль', ipa: 'ˈola ke tal' },
          { target: 'Mucho gusto', translation: 'Приємно познайомитись', phonetics: 'мучо ґусто', ipa: 'ˈmutʃo ˈɣusto' },
        ],
      };
    case 'grammar-table':
      return {
        id,
        kind: 'grammar-table',
        title: 'Граматична таблиця',
        notes: ['Зверніть увагу на закінчення та порядок слів.'],
        tables: [
          {
            headers: ['Особа', 'Форма', 'Приклад'],
            rows: [
              ['Yo', 'soy', 'Yo soy estudiante.'],
              ['Tú', 'eres', 'Tú eres muy amable.'],
            ],
          },
        ],
      };
    case 'dialogue':
      return {
        id,
        kind: 'dialogue',
        title: 'Міні-діалог у живій ситуації',
        notes: ['Прочитайте діалог за ролями або прослухайте кожну репліку.'],
        dialogue: [
          { speaker: 'Ana', target: '¡Buenos días! Un café con leche, por favor.', translation: 'Доброго ранку! Каву з молоком, будь ласка.', note: 'Ввічливе замовлення' },
          { speaker: 'Camarero', target: '¡Claro! Aquí tienes. ¿Algo más?', translation: 'Звісно! Ось, будь ласка. Щось іще?' },
        ],
      };
    case 'callout':
      return {
        id,
        kind: 'callout',
        title: 'Культурна порада',
        notes: [],
        callout: {
          tone: 'culture',
          title: 'Цікавий факт',
          body: 'В Іспанії вітання «¡Buenos días!» зазвичай використовують до обіду (приблизно до 14:00).',
        },
      };
    case 'media':
      return {
        id,
        kind: 'media',
        title: 'Візуальний / Аудіо матеріал',
        notes: [],
        media: {
          mediaKind: 'image',
          url: '/images/course-cover-spain.jpg',
          caption: 'Атмосферна ілюстрація до теми уроку',
          altText: 'Lesson illustration',
        },
      };
    case 'pronunciation':
      return {
        id,
        kind: 'pronunciation',
        title: 'Фокус на вимові',
        notes: ['Тренуйте інтонацію та ритм фрази, звертаючи увагу на наголошений склад.'],
        examples: [
          { target: 'Gracias', translation: 'Дякую', phonetics: 'ґрасіас', ipa: 'ˈɡɾaθjas' },
        ],
      };
    case 'alphabet':
      return {
        id,
        kind: 'alphabet',
        title: 'Інтерактивна абетка',
        notes: ['Натискайте на літери, щоб почути вимову слова-прикладу.'],
      };
    case 'custom':
      return {
        id,
        kind: 'custom',
        title: 'Кастомний тематичний блок',
        accent: 'primary',
        icon: 'sparkles',
        notes: ['Комбінуйте теорію, приклади, діалог, таблицю та поради в одному гнучкому блоці.'],
        callout: {
          tone: 'tip',
          title: 'Лайфхак для запам’ятовування',
          body: 'Спробуйте створити власну асоціацію до нового виразу.',
        },
        examples: [
          { target: '¡Perfecto!', translation: 'Чудово!', phonetics: 'перфекто' },
        ],
      };
    default:
      return {
        id,
        kind: 'theory',
        title: 'Пояснення теми',
        notes: ['Коротке, зрозуміле пояснення нового правила або ситуації.'],
      };
  }
}

export function createDefaultAlphabetLetters(): readonly HandbookAlphabetLetter[] {
  return [
    { letter: 'A', name: 'a', word: 'Amigo', translation: 'Друг', note: 'Завжди вимовляється чітко [а].' },
    { letter: 'Ñ', name: 'eñe', word: 'España', translation: 'Іспанія', note: 'М’який звук [нь], візитівка іспанської.' },
  ];
}

export function createEmptyHandbookDocument(title = 'Новий урок'): HandbookDocument {
  return {
    schema: 'langlab.handbook.v1',
    location: 'Madrid · A1',
    estimatedMinutes: 15,
    xpReward: 60,
    objectives: ['Засвоїти базові вирази теми', 'Закріпити матеріал у діалозі та міні-тесті'],
    sections: [
      {
        id: 'sec-1',
        label: '01 · Старт',
        title: title || 'Вступний розділ',
        description: 'Інтерактивне пояснення, приклади з озвученням і практика.',
        blocks: [
          createDefaultBlock('theory'),
          createDefaultBlock('vocabulary'),
          createDefaultBlock('dialogue'),
          createDefaultBlock('callout'),
        ],
      },
    ],
    practice: {
      words: ['¡Hola!', 'Gracias', 'Por favor'],
      gaps: [{ prompt: '¡___ días!', solution: 'Buenos' }],
      translations: [{ prompt: 'Привіт! Як справи?', solution: '¡Hola! ¿Cómo estás?' }],
    },
    quiz: [
      {
        prompt: 'Як ввічливо сказати «Дякую» іспанською?',
        options: ['Gracias', 'Adiós', 'Perdón'],
        answer: 0,
        why: '«Gracias» означає «Дякую».',
      },
    ],
    reviewLists: [
      {
        title: 'Словник уроку',
        items: [
          { term: '¡Hola!', meaning: 'Привіт!' },
          { term: 'Gracias', meaning: 'Дякую' },
        ],
      },
    ],
    mission: {
      title: 'Міні-місія уроку',
      prompt: 'Напишіть 2 короткі речення-привітання та представтесь.',
      criteria: ['Використайте привітання', 'Додайте ввічливе слово'],
    },
  };
}

export function cloneHandbookEditable(doc: HandbookDocument): {
  schema: string;
  location: string;
  heroImageUrl: string | null;
  estimatedMinutes: number;
  xpReward: number;
  objectives: string[];
  sections: {
    id: string;
    label: string;
    title: string;
    description: string;
    blocks: {
      id: string;
      kind: HandbookBlockKind;
      title: string;
      accent?: 'primary' | 'warm' | 'sky' | 'success' | 'rose' | null;
      icon?: string | null;
      notes: string[];
      tables: { headers: string[]; rows: string[][] }[];
      examples: { target: string; translation: string; phonetics: string; ipa: string }[];
      dialogue: { speaker: string; target: string; translation: string; note: string }[];
      callout: HandbookCallout | null;
      media: HandbookMedia | null;
    }[];
    letters: { letter: string; name: string; word: string; translation: string; note: string }[];
  }[];
  practice: {
    words: string[];
    gaps: { prompt: string; solution: string }[];
    translations: { prompt: string; solution: string }[];
  };
  quiz: { prompt: string; options: string[]; answer: number; why: string }[];
  reviewLists: { title: string; items: { term: string; meaning: string }[] }[];
  mission: HandbookMission;
} {
  return {
    schema: doc.schema || 'langlab.handbook.v1',
    location: doc.location || '',
    heroImageUrl: doc.heroImageUrl ?? null,
    estimatedMinutes: doc.estimatedMinutes || 15,
    xpReward: doc.xpReward || 60,
    objectives: [...(doc.objectives ?? [])],
    sections: (doc.sections ?? []).map((sec, sIdx) => ({
      id: sec.id || `sec-${sIdx + 1}`,
      label: sec.label || `0${sIdx + 1}`,
      title: sec.title || `Розділ ${sIdx + 1}`,
      description: sec.description || '',
      letters: (sec.letters ?? []).map((l) => ({
        letter: l.letter ?? '',
        name: l.name ?? '',
        word: l.word ?? '',
        translation: l.translation ?? '',
        note: l.note ?? '',
      })),
      blocks: (sec.blocks ?? []).map((b) => ({
        id: b.id || createBlockUid(),
        kind: detectBlockKind(b),
        title: b.title || '',
        accent: b.accent ?? null,
        icon: b.icon ?? null,
        notes: [...(b.notes ?? [])],
        tables: (b.tables ?? []).map((t: HandbookTable) => ({
          headers: [...t.headers],
          rows: t.rows.map((r) => [...r]),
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
        callout: b.callout ? { ...b.callout } : null,
        media: b.media ? { ...b.media } : null,
      })),
    })),
    practice: {
      words: [...(doc.practice?.words ?? [])],
      gaps: (doc.practice?.gaps ?? []).map((g) => ({ prompt: g.prompt, solution: g.solution })),
      translations: (doc.practice?.translations ?? []).map((t) => ({ prompt: t.prompt, solution: t.solution })),
    },
    quiz: (doc.quiz ?? []).map((q: HandbookQuizQuestion) => ({
      prompt: q.prompt,
      options: [...q.options],
      answer: q.answer,
      why: q.why,
    })),
    reviewLists: (doc.reviewLists ?? []).map((rl: HandbookReviewList) => ({
      title: rl.title,
      items: rl.items.map((it) => ({ term: it.term, meaning: it.meaning })),
    })),
    mission: doc.mission
      ? { title: doc.mission.title, prompt: doc.mission.prompt, criteria: [...doc.mission.criteria] }
      : { title: '', prompt: '', criteria: [] },
  };
}

export type EditableHandbookDocument = ReturnType<typeof cloneHandbookEditable>;
export type EditableHandbookBlock = EditableHandbookDocument['sections'][number]['blocks'][number];

export function serializeEditableHandbook(doc: EditableHandbookDocument): string {
  const cleaned: HandbookDocument = {
    schema: 'langlab.handbook.v1',
    location: doc.location.trim(),
    ...(doc.heroImageUrl?.trim() ? { heroImageUrl: doc.heroImageUrl.trim() } : {}),
    estimatedMinutes: Math.max(1, Number(doc.estimatedMinutes) || 15),
    xpReward: Math.max(10, Number(doc.xpReward) || 60),
    objectives: doc.objectives.map((o) => o.trim()).filter((o) => o.length > 0),
    sections: doc.sections.map((sec, idx) => ({
      id: sec.id || `sec-${idx + 1}`,
      label: sec.label.trim() || `0${idx + 1}`,
      title: sec.title.trim() || `Section ${idx + 1}`,
      description: sec.description.trim(),
      ...(sec.letters.length > 0 ? { letters: sec.letters } : {}),
      blocks: sec.blocks.map((blk) => ({
        id: blk.id,
        kind: blk.kind,
        title: blk.title.trim(),
        ...(blk.accent ? { accent: blk.accent } : {}),
        ...(blk.icon ? { icon: blk.icon } : {}),
        notes: blk.notes.map((n) => n.trim()).filter((n) => n.length > 0),
        ...(blk.tables.length > 0 ? { tables: blk.tables } : {}),
        ...(blk.examples.length > 0
          ? {
              examples: blk.examples
                .filter((e) => e.target.trim().length > 0)
                .map((e) => ({
                  target: e.target.trim(),
                  translation: e.translation.trim(),
                  ...(e.phonetics.trim() ? { phonetics: e.phonetics.trim() } : {}),
                  ...(e.ipa.trim() ? { ipa: e.ipa.trim() } : {}),
                })),
            }
          : {}),
        ...(blk.dialogue.length > 0
          ? {
              dialogue: blk.dialogue
                .filter((d) => d.target.trim().length > 0)
                .map((d) => ({
                  speaker: d.speaker.trim() || 'Speaker',
                  target: d.target.trim(),
                  translation: d.translation.trim(),
                  ...(d.note.trim() ? { note: d.note.trim() } : {}),
                })),
            }
          : {}),
        ...(blk.callout && (blk.callout.title.trim() || blk.callout.body.trim())
          ? { callout: { tone: blk.callout.tone, title: blk.callout.title.trim(), body: blk.callout.body.trim() } }
          : {}),
        ...(blk.media && blk.media.url.trim()
          ? {
              media: {
                mediaKind: blk.media.mediaKind,
                url: blk.media.url.trim(),
                caption: blk.media.caption?.trim() || null,
                altText: blk.media.altText?.trim() || null,
              },
            }
          : {}),
      })),
    })),
    practice:
      doc.practice.words.length > 0 || doc.practice.gaps.length > 0 || doc.practice.translations.length > 0
        ? ({
            words: doc.practice.words.map((w) => w.trim()).filter((w) => w.length > 0),
            gaps: doc.practice.gaps.filter((g) => g.prompt.trim().length > 0),
            translations: doc.practice.translations.filter((t) => t.prompt.trim().length > 0),
          } satisfies HandbookPractice)
        : null,
    quiz: doc.quiz
      .filter((q) => q.prompt.trim().length > 0)
      .map((q) => ({
        prompt: q.prompt.trim(),
        options: q.options.map((o) => o.trim()),
        answer: Math.max(0, Math.min(q.answer, Math.max(0, q.options.length - 1))),
        why: q.why.trim(),
      })),
    reviewLists: doc.reviewLists
      .filter((rl) => rl.title.trim().length > 0 && rl.items.length > 0)
      .map((rl) => ({
        title: rl.title.trim(),
        items: rl.items.filter((i) => i.term.trim().length > 0),
      })),
    mission:
      doc.mission.title.trim() || doc.mission.prompt.trim()
        ? {
            title: doc.mission.title.trim(),
            prompt: doc.mission.prompt.trim(),
            criteria: doc.mission.criteria.map((c) => c.trim()).filter((c) => c.length > 0),
          }
        : null,
  };

  return JSON.stringify(cleaned, null, 2);
}
