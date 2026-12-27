import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import {
  AutoOrganizeDecksResponseDto,
  CompleteSrsSessionResponse,
  CourseEnrollmentDto,
  CreateVocabularyDeckRequest,
  DictionaryResponseDto,
  DueReviewsQueueDto,
  LearningPathDto,
  LessonLexemeItemDto,
  PatchUserWordRequest,
  RateReviewCardResponse,
  SaveUserWordRequest,
  SrsRatingValue,
  UpdateVocabularyDeckRequest,
  UserWordDto,
  VocabularyDeckDto,
  VocabularyDecksResponseDto,
} from './vocabulary.models';

@Service()
export class VocabularyApiService {
  private readonly http = inject(HttpClient);
  private readonly revisions = signal<ReadonlyMap<string, number>>(new Map());

  revision(language: string): number {
    return this.revisions().get(language) ?? 0;
  }

  enrollInCourse(courseId: string): Observable<CourseEnrollmentDto> {
    return this.http.post<CourseEnrollmentDto>(API_ROUTES.meEnrollments, { courseId });
  }

  getLearningPath(language?: string, courseSlug?: string | null): Observable<LearningPathDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    if (courseSlug) params = params.set('courseSlug', courseSlug);
    return this.http.get<LearningPathDto>(API_ROUTES.meLearningPath, { params });
  }

  getLessonVocabulary(lessonId: string): Observable<readonly LessonLexemeItemDto[]> {
    return this.http.get<readonly LessonLexemeItemDto[]>(
      `${API_ROUTES.lessons}/${encodeURIComponent(lessonId)}/vocabulary`,
    );
  }

  getCuratedLexemes(language?: string, q?: string | null): Observable<readonly LessonLexemeItemDto[]> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    if (q) params = params.set('q', q);
    return this.http.get<readonly LessonLexemeItemDto[]>(API_ROUTES.lexemes, { params });
  }

  getDictionary(filters: {
    language?: string;
    q?: string | null;
    topic?: string | null;
    level?: string | null;
    status?: string | null;
    favoritesOnly?: boolean;
    deckId?: string | null;
    unassignedOnly?: boolean;
  }): Observable<DictionaryResponseDto> {
    let params = new HttpParams();
    if (filters.language) params = params.set('language', filters.language);
    if (filters.q) params = params.set('q', filters.q);
    if (filters.topic) params = params.set('topic', filters.topic);
    if (filters.level) params = params.set('level', filters.level);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.favoritesOnly) params = params.set('favoritesOnly', 'true');
    if (filters.deckId) params = params.set('deckId', filters.deckId);
    if (filters.unassignedOnly) params = params.set('unassignedOnly', 'true');
    return this.http.get<DictionaryResponseDto>(API_ROUTES.meWords, { params });
  }

  saveWord(request: SaveUserWordRequest, locale?: string): Observable<UserWordDto> {
    const params = locale ? { locale } : undefined;
    return this.http.post<UserWordDto>(API_ROUTES.meWords, request, { params }).pipe(
      tap(word => this.revisions.update(values => new Map(values).set(
        word.targetLanguage, (values.get(word.targetLanguage) ?? 0) + 1,
      ))),
    );
  }

  importStarterPack(language?: string): Observable<{ readonly added: number }> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.post<{ readonly added: number }>(API_ROUTES.meWordsImportStarter, {}, { params });
  }

  patchWord(wordId: string, request: PatchUserWordRequest): Observable<UserWordDto> {
    return this.http.patch<UserWordDto>(
      `${API_ROUTES.meWords}/${encodeURIComponent(wordId)}`,
      request,
    );
  }

  deleteWord(wordId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROUTES.meWords}/${encodeURIComponent(wordId)}`);
  }

  getDueReviews(
    language?: string,
    limit = 20,
    options?: { readonly deckId?: string | null; readonly practiceAll?: boolean },
  ): Observable<DueReviewsQueueDto> {
    let params = new HttpParams().set('limit', String(limit));
    if (language) params = params.set('language', language);
    if (options?.deckId) params = params.set('deckId', options.deckId);
    if (options?.practiceAll) params = params.set('practiceAll', 'true');
    return this.http.get<DueReviewsQueueDto>(API_ROUTES.meReviewsDue, { params });
  }

  getDecks(language?: string): Observable<VocabularyDecksResponseDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.get<VocabularyDecksResponseDto>(API_ROUTES.meVocabularyDecks, { params });
  }

  createDeck(request: CreateVocabularyDeckRequest): Observable<VocabularyDeckDto> {
    return this.http.post<VocabularyDeckDto>(API_ROUTES.meVocabularyDecks, request).pipe(
      tap((deck) => this.bumpRevision(deck.targetLanguage)),
    );
  }

  updateDeck(deckId: string, request: UpdateVocabularyDeckRequest): Observable<VocabularyDeckDto> {
    return this.http.patch<VocabularyDeckDto>(
      `${API_ROUTES.meVocabularyDecks}/${encodeURIComponent(deckId)}`,
      request,
    ).pipe(tap((deck) => this.bumpRevision(deck.targetLanguage)));
  }

  deleteDeck(deckId: string, language?: string): Observable<void> {
    return this.http.delete<void>(
      `${API_ROUTES.meVocabularyDecks}/${encodeURIComponent(deckId)}`,
    ).pipe(tap(() => { if (language) this.bumpRevision(language); }));
  }

  addWordsToDeck(deckId: string, wordIds: readonly string[]): Observable<VocabularyDeckDto> {
    return this.http.post<VocabularyDeckDto>(
      `${API_ROUTES.meVocabularyDecks}/${encodeURIComponent(deckId)}/words`,
      { wordIds },
    ).pipe(tap((deck) => this.bumpRevision(deck.targetLanguage)));
  }

  removeWordFromDeck(deckId: string, wordId: string): Observable<VocabularyDeckDto> {
    return this.http.delete<VocabularyDeckDto>(
      `${API_ROUTES.meVocabularyDecks}/${encodeURIComponent(deckId)}/words/${encodeURIComponent(wordId)}`,
    ).pipe(tap((deck) => this.bumpRevision(deck.targetLanguage)));
  }

  autoOrganizeDecks(language?: string): Observable<AutoOrganizeDecksResponseDto> {
    let params = new HttpParams();
    if (language) params = params.set('language', language);
    return this.http.post<AutoOrganizeDecksResponseDto>(
      API_ROUTES.meVocabularyDecksAutoOrganize,
      {},
      { params },
    ).pipe(tap(() => { if (language) this.bumpRevision(language); }));
  }

  private bumpRevision(language: string): void {
    this.revisions.update((values) => new Map(values).set(language, (values.get(language) ?? 0) + 1));
  }

  rateCard(
    userWordId: string,
    requestId: string,
    rating: SrsRatingValue,
    expectedVersion?: number,
  ): Observable<RateReviewCardResponse> {
    return this.http.post<RateReviewCardResponse>(
      `${API_ROUTES.meReviews}/${encodeURIComponent(userWordId)}/rate`,
      { requestId, rating, expectedVersion },
    );
  }

  completeSrsSession(
    sessionKey: string,
    reviewedCount: number,
    durationSeconds: number,
  ): Observable<CompleteSrsSessionResponse> {
    return this.http.post<CompleteSrsSessionResponse>(
      `${API_ROUTES.meReviews}/complete-session`,
      { sessionKey, reviewedCount, durationSeconds },
    );
  }
}
