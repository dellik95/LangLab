import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { SessionStore } from '../../../core/session/session.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { LexemeLookupDto, WordLookupService } from '../../../core/vocabulary/word-lookup.service';
import { WordContextMenuService } from './word-context-menu.service';
import { WordMenuCoordinator } from './word-menu-coordinator';

function setup() {
  const generation = signal(1);
  const authenticated = signal(true);
  const replies: ((value: LexemeLookupDto) => void)[] = [];
  let resolveSave!: (value: LexemeLookupDto) => void;
  const save = new Promise<LexemeLookupDto>(resolve => { resolveSave = resolve; });
  const lookup = vi.fn(() => new Promise<LexemeLookupDto>(resolve => replies.push(resolve)));
  const saveToDictionary = vi.fn(() => save);
  TestBed.configureTestingModule({ providers: [
    { provide: SessionStore, useValue: { isAuthenticated: authenticated, sessionGeneration: generation, hasEntitlement: () => true } },
    { provide: SpeechService, useValue: { supported: signal(false), isSpeakingText: () => false } },
    { provide: VocabularyApiService, useValue: {} },
    { provide: WordLookupService, useValue: { lookup, saveToDictionary } },
  ] });
  const state = TestBed.inject(WordContextMenuService);
  const menu = TestBed.runInInjectionContext(() => new WordMenuCoordinator());
  const open = (word: string, contextSentence: string) => {
    state.open({ word, targetLanguage: 'es', contextSentence, lessonId: 'demo', x: 20, y: 25 });
    TestBed.tick();
  };
  return { open, menu, generation, authenticated, replies, resolveSave: () => resolveSave(answer('банк')), lookup, saveToDictionary };
}

const answer = (translation: string): LexemeLookupDto => ({
  lemma: 'banco', term: 'banco', targetLanguage: 'es', translation, partOfSpeech: 'noun', levelCode: 'A1',
  pronunciationIpa: null, grammarNote: null, contextExample: '', source: 'Course', lexemeId: null, savedUserWordId: null,
});

it('waits for explicit translate click before calling lookup and resets on next phrase', async () => {
  const { open, menu, replies, lookup } = setup();
  open('Hola mundo', 'Hola mundo');
  expect(lookup).not.toHaveBeenCalled();
  expect(menu.view().canTranslate).toBe(true);
  expect(menu.view().translated).toBe(false);

  menu.translate();
  TestBed.tick();
  expect(lookup).toHaveBeenCalledTimes(1);
  expect(menu.view().canTranslate).toBe(false);
  replies[0](answer('Привіт світе'));
  await expect.poll(() => menu.view().lookupResult?.translation).toBe('Привіт світе');

  open('Buenos días', 'Buenos días');
  expect(lookup).toHaveBeenCalledTimes(1);
  expect(menu.view().canTranslate).toBe(true);
  expect(menu.view().lookupResult).toBeNull();
});

it('ignores late responses for the same word in different contexts and after close', async () => {
  const { open, menu, replies } = setup();
  open('banco', 'El banco central');
  menu.translate();
  TestBed.tick();
  open('banco', 'El banco del parque');
  menu.translate();
  TestBed.tick();
  replies[1](answer('лавка'));
  await expect.poll(() => menu.view().lookupResult?.translation).toBe('лавка');
  replies[0](answer('банк'));
  await Promise.resolve();
  expect(menu.view().lookupResult?.translation).toBe('лавка');
  open('banco', 'En el banco');
  menu.translate();
  TestBed.tick();
  menu.close();
  replies[2](answer('банк'));
  TestBed.tick();
  expect(menu.view().menu).toBeNull();
  expect(menu.view().lookupResult).toBeNull();
});

it('keeps a late save out of another selection and clears the menu on account change', async () => {
  const { open, menu, replies, resolveSave, generation, authenticated, saveToDictionary, lookup } = setup();
  open('banco', 'El banco central');
  menu.translate();
  TestBed.tick();
  replies[0](answer('банк'));
  await expect.poll(() => menu.view().hasRealTranslation).toBe(true);
  const pending = menu.add();
  await menu.add();
  expect(saveToDictionary).toHaveBeenCalledOnce();
  open('banco', 'El banco del parque');
  menu.translate();
  TestBed.tick();
  resolveSave();
  await pending;
  expect(menu.view().isAlreadySaved).toBe(false);
  authenticated.set(false);
  generation.update(n => n + 1);
  TestBed.tick();
  expect(menu.view().menu).toBeNull();
  replies[1](answer('лавка'));
  open('banco', 'Guest');
  await menu.add();
  expect(lookup).toHaveBeenCalledTimes(2);
  expect(menu.view().lookupResult).toBeNull();
  expect(menu.view().manualMode).toBe(false);
});

it('sends context only after explicit selection and resets it for the next word', async () => {
  const { open, menu, replies, lookup } = setup();
  open('banco', 'El banco central');
  menu.translate();
  TestBed.tick();
  replies[0](answer('банк'));
  await expect.poll(() => menu.view().canUseContext).toBe(true);
  expect(lookup).toHaveBeenLastCalledWith('banco', 'es', 'El banco central', 'demo', undefined, false);
  menu.toggleContext();
  TestBed.tick();
  expect(lookup).toHaveBeenLastCalledWith('banco', 'es', 'El banco central', 'demo', undefined, true);
  open('banco', 'Un banco del parque');
  menu.translate();
  TestBed.tick();
  expect(lookup).toHaveBeenLastCalledWith('banco', 'es', 'Un banco del parque', 'demo', undefined, false);
  replies[2]({ ...answer('лавка'), source: 'Lesson' });
  await expect.poll(() => menu.view().lookupResult?.translation).toBe('лавка');
  expect(menu.view().canUseContext).toBe(false);
});
