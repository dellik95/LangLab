import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, expect, it } from 'vitest';
import { LanguageRegistryStore } from './language-registry.store';

const options = {
  levels: ['Intro', 'Advanced'], defaultAiLevel: 'Advanced', levelScale: 'School',
  programs: ['Business'], goals: ['study'], interests: ['travel'],
  tutorModes: ['grammar'], writingTypes: ['email'], exerciseTypes: ['Mixed'],
  exerciseMinCount: 1, exerciseMaxCount: 4, defaultExerciseCount: 3,
  dailyMinutes: [6, 12], defaultDailyMinutes: 6, instructionLocales: ['uk'],
  languages: [
    { code: 'it', isEnabled: true, specialChars: ['à'] },
    { code: 'es', isEnabled: false, specialChars: [] },
  ],
};

afterEach(() => localStorage.removeItem('langlab.learningOptions.v1'));

it('shares a single public resource, preserves choices and keeps the last valid options on failure', async () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const ref = TestBed.inject(ApplicationRef);
  const http = TestBed.inject(HttpTestingController);
  const store = TestBed.inject(LanguageRegistryStore);
  const learner = store.levelSelection();
  const tutor = store.levelSelection(true);
  const response = () => {
    TestBed.tick();
    return http.expectOne('/api/languages/options');
  };
  response().flush(options);
  await ref.whenStable();
  expect(learner()).toBe('Intro');
  expect(tutor()).toBe('Advanced');
  expect(store.defaultLanguage()?.code).toBe('it');
  expect(store.hasMultipleLanguages()).toBe(false);
  expect(store.dailyMinutes()).toEqual([6, 12]);
  expect(store.programs()).toEqual(['Business']);
  expect(store.tutorModes()).toEqual(['grammar']);
  expect(store.writingTypes()).toEqual(['email']);
  expect(store.exerciseCounts()).toEqual([1, 2, 3, 4]);
  expect(store.dailyMinutesSelection()()).toBe(6);
  learner.set('Advanced');
  store.reload();
  response().flush({ ...options, programs: ['New'] });
  await ref.whenStable();
  expect(learner()).toBe('Advanced');
  store.reload();
  response().flush({ ...options, levels: [] });
  await ref.whenStable();
  expect(store.programs()).toEqual(['New']);
  expect(learner()).toBe('Advanced');
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
  const cold = TestBed.inject(LanguageRegistryStore);
  expect(cold.levels()).toEqual(options.levels);
  TestBed.tick();
  TestBed.inject(HttpTestingController).expectOne('/api/languages/options').error(new ProgressEvent('offline'));
  await TestBed.inject(ApplicationRef).whenStable();
  expect(cold.programs()).toEqual(['New']);
});
