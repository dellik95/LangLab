import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import {
  CompleteSrsSessionResponse,
  CourseEnrollmentDto,
  DictionaryResponseDto,
  DueReviewsQueueDto,
  LearningPathDto,
  LessonLexemeItemDto,
  PatchUserWordRequest,
  RateReviewCardResponse,
  SaveUserWordRequest,
  SrsRatingValue,
  UserWordDto,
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
  }): Observable<DictionaryResponseDto> {
    let params = new HttpParams();
    if (filters.language) params = params.set('language', filters.language);
    if (filters.q) params = params.set('q', filters.q);
    if (filters.topic) params = params.set('topic', filters.topic);
    if (filters.level) params = params.set('level', filters.level);
    if (filters.status) params = params.set('status', filters.status);
    if (filters.favoritesOnly) params = params.set('favoritesOnly', 'true');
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

  getDueReviews(language?: string, limit = 20): Observable<DueReviewsQueueDto> {
    let params = new HttpParams().set('limit', String(limit));
    if (language) params = params.set('language', language);
    return this.http.get<DueReviewsQueueDto>(API_ROUTES.meReviewsDue, { params });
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
