import { ReviewSession } from '../review-session';
import { reviewShortcut } from '../review-controls';
import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { StudentProgressStore } from '../../../core/progress/student-progress.store';
import { SpeechService } from '../../../core/speech/speech.service';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { VocabularyFlashcardsTab } from './vocabulary-flashcards-tab';

function setup() {
  const rateCard = vi.fn().mockReturnValue(of({}));
  const completeSrsSession = vi.fn().mockReturnValue(of({ reviewedCount: 1 }));
  TestBed.configureTestingModule({
    providers: [
      { provide: VocabularyApiService, useValue: { rateCard, completeSrsSession } },
      { provide: StudentProgressStore, useValue: { loadRewards: vi.fn() } },
      { provide: SpeechService, useValue: {} },
    ],
  });
  const fixture = TestBed.createComponent(VocabularyFlashcardsTab);
  fixture.componentRef.setInput('activeLanguage', 'es');
  fixture.componentRef.setInput('dueQueue', { cards: [{ userWordId: 'word', version: 7 }] });
  return { fixture, tab: fixture.componentInstance, rateCard, completeSrsSession };
}

describe('FSRS review attempts', () => {
  it('retries the same rating and version when its response was lost', async () => {
    const { tab, rateCard, completeSrsSession } = setup();
    rateCard.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })));
    await tab['rateCurrentCard']('Good');
    expect(completeSrsSession).not.toHaveBeenCalled();
    await tab['rateCurrentCard']('Easy');
    expect(rateCard).toHaveBeenCalledTimes(1);
    await tab['rateCurrentCard']('Good');
    expect(rateCard.mock.calls[0]).toEqual(['word', expect.any(String), 'Good', 7]);
    expect(rateCard.mock.calls[1]).toEqual(rateCard.mock.calls[0]);
    expect(completeSrsSession).toHaveBeenCalledTimes(1);
  });

  it('keeps the session request stable without rating the last card again', async () => {
    const { tab, rateCard, completeSrsSession } = setup();
    completeSrsSession.mockReturnValueOnce(throwError(() => new Error('response lost')));
    await tab['rateCurrentCard']('Good');
    expect(tab['pendingCompletion']()?.count).toBe(1);
    await tab['rateCurrentCard']('Again');
    await tab['finishSession']();
    expect(rateCard).toHaveBeenCalledTimes(1);
    expect(completeSrsSession.mock.calls[1]).toEqual(completeSrsSession.mock.calls[0]);
    expect(tab['pendingCompletion']()).toBeNull();
    expect(tab['srsSessionDone']()?.reviewedCount).toBe(1);
  });

  it('requests a fresh queue after a concurrent rating without completing the session', async () => {
    const { tab, rateCard, completeSrsSession } = setup();
    const refresh = vi.fn();
    tab.queueRefreshRequested.subscribe(refresh);
    rateCard.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 409 })));
    await tab['rateCurrentCard']('Hard');
    expect(refresh).toHaveBeenCalledTimes(1);
    expect(completeSrsSession).not.toHaveBeenCalled();
    expect(tab['reviewedInSession']()).toBe(0);
  });

  it('recovers the outstanding command and then only the summary after remount', () => {
    const key = 'langlab:test:review';
    const original = new ReviewSession(key);
    const command = original.begin({ userWordId: 'w', version: 3 }, 'Good', true);
    const restored = new ReviewSession(key);
    expect(restored.pending().rating).toEqual(command);
    restored.rated();
    const finishing = new ReviewSession(key);
    expect(finishing.pending().rating).toBeUndefined();
    expect(finishing.pending().completion).toEqual(restored.pending().completion);
    finishing.restart();
    expect(sessionStorage.getItem(key)).toBeNull();
  });

  it('closes the deleted card and ignores late ratings in a different language', async () => {
    const { fixture, tab, rateCard, completeSrsSession } = setup();
    tab['flipCard']();
    expect(tab['cardFlipped']()).toBe(true);
    const response = new Subject<unknown>();
    rateCard.mockReturnValueOnce(response);
    const save = tab['rateCurrentCard']('Easy');
    fixture.componentRef.setInput('dueQueue', { cards: [] });
    expect(tab['currentCard']()).toBeNull();
    expect(tab['cardFlipped']()).toBe(false);
    fixture.componentRef.setInput('activeLanguage', 'de');
    response.next({});
    await save;
    expect(completeSrsSession).not.toHaveBeenCalled();
    expect(tab['reviewedInSession']()).toBe(0);
    expect(reviewShortcut(new KeyboardEvent('keydown', { key: '2', isComposing: true }))).toBeNull();
  });
});
