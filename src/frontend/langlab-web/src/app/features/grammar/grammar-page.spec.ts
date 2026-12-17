import { SessionStore } from '../../core/session/session.store';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { GrammarApiService } from '../../core/learning/grammar-api.service';
import { GrammarPage } from './grammar-page';

describe('GrammarPage', () => {
  it('GrammarPage loads DB topics, switches topics, and renders Spanish formula + examples with lang="es"', async () => {
    const learningStub = {
      listGrammarTopics: () =>
        of([
          {
            id: 'g-1',
            targetLanguage: 'es',
            slug: 'presente-regular',
            titleUk: 'Теперішній час',
            titleEn: 'Present Tense',
            category: 'tenses',
            levelCode: 'A1',
            summaryUk: 'Правильні дієслова',
            summaryEn: 'Regular verbs',
            formula: '-AR: -o, -as, -a',
            exampleCount: 1,
            exerciseCount: 2,
            status: 'Published',
          },
          {
            id: 'g-2',
            targetLanguage: 'es',
            slug: 'ser-vs-estar',
            titleUk: 'Ser vs Estar',
            titleEn: 'Ser vs Estar',
            category: 'verbs',
            levelCode: 'A1',
            summaryUk: 'Два дієслова бути',
            summaryEn: 'Two verbs to be',
            formula: 'SER: soy, eres | ESTAR: estoy, estás',
            exampleCount: 1,
            exerciseCount: 2,
            status: 'Published',
          },
        ]),
      getGrammarTopic: (slug: string) =>
        of(
          slug === 'ser-vs-estar'
            ? {
                id: 'g-2',
                targetLanguage: 'es',
                slug: 'ser-vs-estar',
                titleUk: 'Ser vs Estar',
                titleEn: 'Ser vs Estar',
                category: 'verbs',
                levelCode: 'A1',
                summaryUk: 'Два дієслова бути',
                summaryEn: 'Two verbs to be',
                explanationUk: 'Пояснення ser vs estar',
                explanationEn: 'Explanation',
                formula: 'SER: soy, eres | ESTAR: estoy, estás',
                rules: [],
                commonMistakes: [],
                examples: [
                  {
                    id: 'ex-2',
                    targetText: 'Soy de Ucrania.',
                    translationUk: 'Я з України.',
                    translationEn: 'I am from Ukraine.',
                    noteUk: null,
                    noteEn: null,
                  },
                ],
                linkedExerciseCount: 2,
                status: 'Published',
              }
            : {
                id: 'g-1',
                targetLanguage: 'es',
                slug: 'presente-regular',
                titleUk: 'Теперішній час',
                titleEn: 'Present Tense',
                category: 'tenses',
                levelCode: 'A1',
                summaryUk: 'Правильні дієслова',
                summaryEn: 'Regular verbs',
                explanationUk: 'Пояснення',
                explanationEn: 'Explanation',
                formula: '-AR: -o, -as, -a',
                rules: [],
                commonMistakes: [],
                examples: [
                  {
                    id: 'ex-1',
                    targetText: 'Me levanto a las siete.',
                    translationUk: 'Я встаю о сьомій.',
                    translationEn: 'I wake up at seven.',
                    noteUk: null,
                    noteEn: null,
                  },
                ],
                linkedExerciseCount: 2,
                status: 'Published',
              },
        ),
    };

    TestBed.configureTestingModule({
      imports: [GrammarPage],
      providers: [provideRouter([]), { provide: GrammarApiService, useValue: learningStub }],
    });

    const fixture = TestBed.createComponent(GrammarPage);
    fixture.detectChanges();
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent as string).toContain('Me levanto a las siete.');

    const topicButtons = fixture.nativeElement.querySelectorAll('aside nav button') as NodeListOf<HTMLButtonElement>;
    topicButtons[1].click(); // Ser vs Estar
    await new Promise((r) => setTimeout(r, 0));
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Soy de Ucrania');
    expect(fixture.nativeElement.querySelector('[lang="es"]')).not.toBeNull();
  });

  it('rejects topics from the previous language and clears its filters', async () => {
    const api = {
      listGrammarTopics: () => of([{ targetLanguage: 'es', slug: 'old', levelCode: 'A1', category: 'verbs' }]),
      getGrammarTopic: () => of({ targetLanguage: 'es', slug: 'old' }),
    };
    TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: GrammarApiService, useValue: api }] });
    TestBed.overrideComponent(GrammarPage, { set: { template: '', imports: [] } });
    const signIn = (language: string) => TestBed.inject(SessionStore).setSession({
      accessToken: 'test', expiresAtUtc: '', user: {
        id: 'student', email: 'test@example.com', displayName: 'Student', uiLocale: 'uk',
        activeTargetLanguage: language, roles: ['Student'], onboardingCompleted: true,
      },
    });
    signIn('es');
    const fixture = TestBed.createComponent(GrammarPage);
    fixture.detectChanges();
    await fixture.whenStable();
    const page = fixture.componentInstance;
    expect(page['activeDbTopic']()?.slug).toBe('old');
    page['selectedLevel'].set('A1');
    signIn('de');
    await fixture.whenStable();
    expect(page['selectedLevel']()).toBe('ALL');
    expect(page['activeDbTopic']()).toBeNull();
    expect(page['dbTopics']()).toEqual([]);
  });
});
