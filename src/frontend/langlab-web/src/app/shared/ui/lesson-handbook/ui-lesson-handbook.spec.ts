import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SpeechService } from '../../../core/speech/speech.service';
import { parseHandbookJson } from './handbook.models';
import { UiLessonHandbook } from './ui-lesson-handbook';

describe('lesson table audio and word menus', () => {
  it('renders the matching game after an examples-only block without notes', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    const examples = ['Hola', 'Adiós', 'Gracias'].map(target => ({ target, translation: target + '!' }));
    const handbook = parseHandbookJson(JSON.stringify({
      sections: [{ id: 'greetings', title: 'Greetings', blocks: [{ title: 'Examples', examples }] }],
    }));
    fixture.componentRef.setInput('lessonId', 'lesson-greetings');
    fixture.componentRef.setInput('title', 'Greetings');
    fixture.componentRef.setInput('handbook', handbook);
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    expect(host.querySelector('ll-handbook-examples')?.textContent).toContain('Gracias');
    expect(host.querySelector('ll-word-match-game button')).not.toBeNull();
  });

  it('only activates Spanish examples and reads the Spanish side of each bilingual cell', () => {
    const spoken: string[] = [];
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SpeechService, useValue: {
        supported: signal(true), isSpeaking: signal(false), isSpeakingText: () => false,
        speak: (text: string) => spoken.push(text), stop: () => {},
      } }],
    });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    fixture.componentRef.setInput('lessonId', 'lesson-r');
    fixture.componentRef.setInput('title', 'R');
    fixture.componentRef.setInput('handbook', {
      objectives: [], quiz: [], reviewLists: [],
      sections: [{ id: 'r', title: 'R', blocks: [{ notes: [], tables: [
        { headers: ['Комбінація', 'Звук', 'Приклад', 'Переклад'], rows: [['CE', '[θe]', 'cena', 'вечеря']] },
        { headers: ['Короткий R', 'Розкотистий RR'], readingColumns: [0, 1],
          rows: [['pero — але', 'perro — собака'], ['caro — дорогий', 'carro — віз'], ['coro — хор', 'corro — я біжу']] },
      ] }] }],
    });
    fixture.detectChanges();
    const host: HTMLElement = fixture.nativeElement;
    const terms = ['cena', 'pero', 'perro', 'caro', 'carro', 'coro', 'corro'];
    expect(Array.from(host.querySelectorAll('td [data-word]'), el => el.textContent)).toEqual(terms);
    expect(host.querySelectorAll('td button').length).toBe(terms.length);
    host.querySelectorAll<HTMLButtonElement>('td button').forEach(button => button.click());
    expect(spoken).toEqual(terms);
    expect(host.textContent).toContain('собака');
  });

  it('renders custom heroImageUrl and inline block media illustrations', () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SpeechService, useValue: {
        supported: signal(true), isSpeaking: signal(false), isSpeakingText: () => false,
        speak: () => {}, stop: () => {},
      } }],
    });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    fixture.componentRef.setInput('lessonId', 'lesson-media');
    fixture.componentRef.setInput('title', 'Tapas');
    fixture.componentRef.setInput('handbook', {
      schema: 'langlab.handbook.v1',
      location: 'Sevilla, España',
      heroImageUrl: '/images/lessons/a1-tapas-bar.webp',
      estimatedMinutes: 20,
      xpReward: 70,
      objectives: [],
      quiz: [],
      reviewLists: [],
      sections: [{
        id: 'scene',
        label: 'Сцена',
        title: 'У тапас-барі',
        description: '',
        blocks: [{
          title: 'Вечір у Тріані',
          notes: ['Спробуй замовити тапас як місцевий.'],
          media: {
            mediaKind: 'image',
            url: '/images/lessons/a1-tapas-bar.webp',
            caption: 'Тапас-бар у севільському районі Тріана',
            altText: 'Ілюстрація іспанського тапас-бару',
          },
        }],
      }],
    });
    fixture.detectChanges();
    const host: HTMLElement = fixture.nativeElement;
    const heroImg = host.querySelector<HTMLImageElement>('header img');
    const figureImg = host.querySelector<HTMLImageElement>('figure img');
    expect(heroImg?.getAttribute('src')).toBe('/images/lessons/a1-tapas-bar.webp');
    expect(figureImg?.getAttribute('src')).toBe('/images/lessons/a1-tapas-bar.webp');
    expect(figureImg?.getAttribute('alt')).toBe('Ілюстрація іспанського тапас-бару');
    expect(host.querySelector('figcaption')?.textContent?.trim()).toBe('Тапас-бар у севільському районі Тріана');
  });

  it('renders all theory note paragraphs inline and resolves localized handbook content', () => {
    const raw = JSON.stringify({
      schema: 'langlab.handbook.v1',
      location: 'Madrid, España',
      estimatedMinutes: 20,
      xpReward: 60,
      objectives: ['Мета 1'],
      sections: [{
        id: 'sec-1',
        label: 'Правило',
        title: 'Правило',
        description: '',
        blocks: [{
          title: 'Правило',
          notes: ['Перший абзац теорії.', 'Другий абзац теорії, який більше не сховано.'],
        }],
      }],
      practice: {
        words: ['hola'],
        gaps: [{ prompt: 'Yo ___ español.', solution: 'hablo', accepted: ['yo hablo'], hint: 'Закінчення -o.', explanation: '1-ша особа однини.' }],
        translations: [],
      },
      quiz: [],
      reviewLists: [],
      localizations: {
        en: {
          location: 'Madrid, Spain',
          objectives: ['Objective 1'],
          sections: [{
            id: 'sec-1',
            label: 'Rule',
            title: 'Rule',
            description: '',
            blocks: [{
              title: 'Rule',
              notes: ['First theory paragraph.', 'Second theory paragraph rendered inline.'],
            }],
          }],
          practice: {
            words: ['hola'],
            gaps: [{ prompt: 'Yo ___ español.', solution: 'hablo', accepted: ['yo hablo'], hint: 'Use -o ending.', explanation: 'First person singular.' }],
            translations: [],
          },
          quiz: [],
          reviewLists: [],
        },
      },
    });

    const ukDoc = parseHandbookJson(raw, 'uk');
    const enDoc = parseHandbookJson(raw, 'en');
    expect(ukDoc?.objectives).toEqual(['Мета 1']);
    expect(enDoc?.objectives).toEqual(['Objective 1']);
    expect(enDoc?.location).toBe('Madrid, Spain');

    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SpeechService, useValue: {
        supported: signal(true), isSpeaking: signal(false), isSpeakingText: () => false,
        speak: () => {}, stop: () => {},
      } }],
    });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    fixture.componentRef.setInput('lessonId', 'lesson-en');
    fixture.componentRef.setInput('title', 'Regular verbs');
    fixture.componentRef.setInput('handbook', enDoc!);
    fixture.detectChanges();

    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';
    expect(text).toContain('First theory paragraph.');
    expect(text).toContain('Second theory paragraph rendered inline.');
  });

  it('renders v2 layout variants, multi-column grid, custom block order, click-to-reveal translations and hides draft blocks', () => {
    const v2 = parseHandbookJson(JSON.stringify({
      schema: 'langlab.lesson.v2',
      location: 'Valencia',
      estimatedMinutes: 10,
      xpReward: 40,
      objectives: [],
      sections: [
        {
          id: 's1',
          label: '01',
          title: 'Flexible Section',
          description: '',
          layout: { columns: 2, spacing: 'normal', surface: 'card' },
          blocks: [
            {
              id: 'q-top',
              kind: 'quiz',
              title: 'Warm-up Quiz',
              notes: [],
              layout: { variant: 'compact', colSpan: 'full' },
              quiz: [{ prompt: 'First check?', options: ['Sí', 'No'], answer: 0, why: 'Yes' }],
            },
            {
              id: 'v-reveal',
              kind: 'vocabulary',
              title: 'Secret Vocab',
              notes: [],
              layout: { variant: 'list', colSpan: 1 },
              behavior: { showTranslations: true, revealTranslationsOnClick: true },
              examples: [{ target: 'Agua', translation: 'Вода' }],
            },
            {
              id: 'hidden-draft',
              kind: 'theory',
              title: 'Instructor Draft',
              notes: ['Internal secret note'],
              behavior: { hiddenInStudentView: true },
            },
          ],
        },
      ],
    }));

    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(UiLessonHandbook);
    fixture.componentRef.setInput('lessonId', 'lesson-v2');
    fixture.componentRef.setInput('title', 'V2 Lesson');
    fixture.componentRef.setInput('mode', 'student');
    fixture.componentRef.setInput('handbook', v2!);
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    // Quiz appears before Vocabulary in exact array order
    const blocks = Array.from(host.querySelectorAll('ll-handbook-block-view'));
    expect(blocks).toHaveLength(2); // hidden-draft excluded in student mode
    expect(blocks[0].textContent).toContain('Warm-up Quiz');
    expect(blocks[1].textContent).toContain('Secret Vocab');
    expect(host.textContent).not.toContain('Internal secret note');

    // Click-to-reveal translation starts hidden and reveals on click
    expect(blocks[1].textContent).not.toContain('Вода');
    const revealBtn = Array.from(blocks[1].querySelectorAll<HTMLButtonElement>('button')).find((b) =>
      b.textContent?.includes('Показати переклад') || b.textContent?.includes('Reveal translation'),
    );
    expect(revealBtn).toBeDefined();
    revealBtn!.click();
    fixture.detectChanges();
    expect(blocks[1].textContent).toContain('Вода');
  });
});
