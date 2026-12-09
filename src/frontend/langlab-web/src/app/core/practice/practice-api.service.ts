import type { SpeechPlaybackUrl } from '../speech/speech.service';
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import {
  AdminExerciseDto,
  CompleteSessionResponse,
  CreateAdminExerciseRequest,
  DictationTranscriptDto,
  ExerciseSessionDto,
  ExerciseTypeValue,
  GradeResultDto,
  PagedAdminExercisesResponse,
  PracticeOverviewDto,
  SkipSessionItemResponse,
  StartExerciseSessionRequest,
  SubmitSessionAnswerRequest,
  SubmitSessionAnswerResponse,
  UpdateAdminExerciseRequest,
} from './practice.models';

@Service()
export class PracticeApiService {
  private readonly http = inject(HttpClient);

  getOverview(language?: string): Observable<PracticeOverviewDto> {
    let params = new HttpParams();
    if (language) {
      params = params.set('language', language);
    }
    return this.http.get<PracticeOverviewDto>(API_ROUTES.practiceOverview, { params });
  }

  startSession(request: StartExerciseSessionRequest = {}): Observable<ExerciseSessionDto> {
    return this.http.post<ExerciseSessionDto>(API_ROUTES.exerciseSessions, request);
  }

  getSession(sessionId: string): Observable<ExerciseSessionDto> {
    return this.http.get<ExerciseSessionDto>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}`,
    );
  }

  submitAnswer(
    sessionId: string,
    request: SubmitSessionAnswerRequest,
  ): Observable<SubmitSessionAnswerResponse> {
    return this.http.post<SubmitSessionAnswerResponse>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/answers`,
      request,
    );
  }

  skipItem(
    sessionId: string,
    sessionItemId: string,
    reason?: string,
  ): Observable<SkipSessionItemResponse> {
    return this.http.post<SkipSessionItemResponse>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/skip`,
      { sessionItemId, reason },
    );
  }

  getDictationAudio(sessionId: string, sessionItemId: string, voice?: string): Observable<SpeechPlaybackUrl> {
    let params = new HttpParams();
    if (voice) {
      params = params.set('voice', voice);
    }
    return this.http.get<SpeechPlaybackUrl>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/items/${encodeURIComponent(sessionItemId)}/audio`,
      { params },
    );
  }

  getDictationTranscript(
    sessionId: string,
    sessionItemId: string,
  ): Observable<DictationTranscriptDto> {
    return this.http.get<DictationTranscriptDto>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/items/${encodeURIComponent(sessionItemId)}/transcript`,
    );
  }

  completeSession(sessionId: string): Observable<CompleteSessionResponse> {
    return this.http.post<CompleteSessionResponse>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/complete`,
      {},
    );
  }

  retryErrors(sessionId: string): Observable<ExerciseSessionDto> {
    return this.http.post<ExerciseSessionDto>(
      `${API_ROUTES.exerciseSessions}/${encodeURIComponent(sessionId)}/retry-errors`,
      {},
    );
  }

  checkSingleExercise(
    exerciseId: string,
    exerciseVersion: number,
    answer: unknown,
    usedHint = false,
  ): Observable<GradeResultDto> {
    return this.http.post<GradeResultDto>(
      `${API_ROUTES.exercises}/${encodeURIComponent(exerciseId)}/check`,
      { exerciseVersion, answer, usedHint },
    );
  }

  searchAdminExercises(filters: {
    q?: string | null;
    level?: string | null;
    type?: ExerciseTypeValue | null;
    page?: number;
    pageSize?: number;
  }): Observable<PagedAdminExercisesResponse> {
    let params = new HttpParams();
    if (filters.q) params = params.set('q', filters.q);
    if (filters.level) params = params.set('level', filters.level);
    if (filters.type) params = params.set('type', filters.type);
    if (filters.page) params = params.set('page', String(filters.page));
    if (filters.pageSize) params = params.set('pageSize', String(filters.pageSize));
    return this.http.get<PagedAdminExercisesResponse>(API_ROUTES.adminExercises, { params });
  }

  createAdminExercise(request: CreateAdminExerciseRequest): Observable<AdminExerciseDto> {
    return this.http.post<AdminExerciseDto>(API_ROUTES.adminExercises, request);
  }

  updateAdminExercise(
    id: string,
    request: UpdateAdminExerciseRequest,
  ): Observable<AdminExerciseDto> {
    return this.http.put<AdminExerciseDto>(
      `${API_ROUTES.adminExercises}/${encodeURIComponent(id)}`,
      request,
    );
  }
}
