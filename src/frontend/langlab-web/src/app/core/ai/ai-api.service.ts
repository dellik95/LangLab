import { HttpClient, HttpHeaders, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
import { HTTP_HEADERS } from '../constants/app.constants';
import {
  AiConversationDetailDto,
  AiConversationSummaryDto,
  AiQuotaSummaryDto,
  AiReportDto,
  CreateAiConversationRequest,
  CreateSpeechAttemptRequest,
  CreateWritingReviewRequest,
  EvaluatePlacementRequest,
  ExerciseSetDetailDto,
  ExerciseSetSummaryDto,
  GenerateExerciseSetRequest,
  GenerateStudyPlanRequest,
  PlacementEvaluationResultDto,
  PlacementTestDto,
  RoleplayScenarioDto,
  RoleplaySessionDetailDto,
  RoleplaySessionSummaryDto,
  SendRoleplayMessageRequest,
  SendRoleplayMessageResponse,
  SendTutorMessageRequest,
  SendTutorMessageResponse,
  SpeakingPromptDto,
  SpeechAttemptDto,
  SpeechAttemptSummaryDto,
  StartExerciseSetResponse,
  StartRoleplayRequest,
  StudyPlanItemDto,
  StudyPlansOverviewDto,
  SubmitAiReportRequest,
  TranslateTextRequest,
  TranslationHistoryItemDto,
  TranslationResultDto,
  WritingReviewDto,
  WritingReviewSummaryDto,
} from './ai.models';

@Service()
export class AiApiService {
  private readonly http = inject(HttpClient);

  // --- Contextual Translator (#39) ---

  translate(request: TranslateTextRequest): Observable<TranslationResultDto> {
    let headers = new HttpHeaders();
    if (request.requestId) {
      headers = headers.set(HTTP_HEADERS.idempotencyKey, request.requestId);
    }
    return this.http.post<TranslationResultDto>(API_ROUTES.aiTranslations, request, { headers });
  }

  getHistory(limit = 20): Observable<readonly TranslationHistoryItemDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly TranslationHistoryItemDto[]>(API_ROUTES.meTranslations, { params });
  }

  deleteHistoryItem(entryId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROUTES.meTranslations}/${encodeURIComponent(entryId)}`);
  }

  // --- AI Tutor (#40 [A03]) ---

  listConversations(limit = 25): Observable<readonly AiConversationSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly AiConversationSummaryDto[]>(API_ROUTES.aiConversations, { params });
  }

  createConversation(request: CreateAiConversationRequest): Observable<AiConversationSummaryDto> {
    return this.http.post<AiConversationSummaryDto>(API_ROUTES.aiConversations, request);
  }

  getConversationMessages(conversationId: string): Observable<AiConversationDetailDto> {
    return this.http.get<AiConversationDetailDto>(
      `${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}/messages`,
    );
  }

  sendTutorMessage(conversationId: string, request: SendTutorMessageRequest): Observable<SendTutorMessageResponse> {
    const headers = new HttpHeaders().set(HTTP_HEADERS.idempotencyKey, request.clientMessageId);
    return this.http.post<SendTutorMessageResponse>(
      `${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}/messages`,
      request,
      { headers },
    );
  }

  deleteConversation(conversationId: string): Observable<void> {
    return this.http.delete<void>(`${API_ROUTES.aiConversations}/${encodeURIComponent(conversationId)}`);
  }

  // --- Personal Exercise Generator (#41 [A04]) ---

  listExerciseSets(limit = 20): Observable<readonly ExerciseSetSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly ExerciseSetSummaryDto[]>(API_ROUTES.aiExerciseSets, { params });
  }

  generateExerciseSet(request: GenerateExerciseSetRequest): Observable<ExerciseSetDetailDto> {
    let headers = new HttpHeaders();
    if (request.requestId) {
      headers = headers.set(HTTP_HEADERS.idempotencyKey, request.requestId);
    }
    return this.http.post<ExerciseSetDetailDto>(API_ROUTES.aiExerciseSets, request, { headers });
  }

  getExerciseSet(jobId: string): Observable<ExerciseSetDetailDto> {
    return this.http.get<ExerciseSetDetailDto>(`${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}`);
  }

  startExerciseSetSession(jobId: string, startRequestKey: string): Observable<StartExerciseSetResponse> {
    const headers = new HttpHeaders().set(HTTP_HEADERS.idempotencyKey, startRequestKey);
    return this.http.post<StartExerciseSetResponse>(
      `${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}/start`,
      { startRequestKey },
      { headers },
    );
  }

  submitExerciseSetForReview(jobId: string): Observable<ExerciseSetDetailDto> {
    return this.http.post<ExerciseSetDetailDto>(
      `${API_ROUTES.aiExerciseSets}/${encodeURIComponent(jobId)}/submit-review`,
      {},
    );
  }

  // --- AI Roleplay (#88 [AI1]) ---

  listRoleplayScenarios(language: string, locale: string): Observable<readonly RoleplayScenarioDto[]> {
    const params = new HttpParams().set('language', language).set('locale', locale);
    return this.http.get<readonly RoleplayScenarioDto[]>(API_ROUTES.aiRoleplayScenarios, { params });
  }

  listRoleplaySessions(limit = 20): Observable<readonly RoleplaySessionSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly RoleplaySessionSummaryDto[]>(API_ROUTES.aiRoleplays, { params });
  }

  startRoleplaySession(request: StartRoleplayRequest): Observable<RoleplaySessionDetailDto> {
    return this.http.post<RoleplaySessionDetailDto>(API_ROUTES.aiRoleplays, request);
  }

  getRoleplaySession(sessionId: string): Observable<RoleplaySessionDetailDto> {
    return this.http.get<RoleplaySessionDetailDto>(`${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}`);
  }

  sendRoleplayMessage(sessionId: string, request: SendRoleplayMessageRequest): Observable<SendRoleplayMessageResponse> {
    return this.http.post<SendRoleplayMessageResponse>(
      `${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}/messages`,
      request,
    );
  }

  finishRoleplaySession(sessionId: string): Observable<RoleplaySessionDetailDto> {
    return this.http.post<RoleplaySessionDetailDto>(
      `${API_ROUTES.aiRoleplays}/${encodeURIComponent(sessionId)}/finish`,
      {},
    );
  }

  // --- AI Writing Review (#89 [AI2]) ---

  listWritingReviews(limit = 20): Observable<readonly WritingReviewSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly WritingReviewSummaryDto[]>(API_ROUTES.aiWritingReviews, { params });
  }

  createWritingReview(request: CreateWritingReviewRequest): Observable<WritingReviewDto> {
    return this.http.post<WritingReviewDto>(API_ROUTES.aiWritingReviews, request);
  }

  getWritingReview(reviewId: string): Observable<WritingReviewDto> {
    return this.http.get<WritingReviewDto>(`${API_ROUTES.aiWritingReviews}/${encodeURIComponent(reviewId)}`);
  }

  // --- AI Study Plan (#43 [A06]) ---

  getCurrentStudyPlan(language: string): Observable<StudyPlansOverviewDto> {
    const params = new HttpParams().set('language', language);
    return this.http.get<StudyPlansOverviewDto>(`${API_ROUTES.meStudyPlans}/current`, { params });
  }

  generateStudyPlan(request: GenerateStudyPlanRequest): Observable<StudyPlansOverviewDto> {
    return this.http.post<StudyPlansOverviewDto>(`${API_ROUTES.meStudyPlans}/generate`, request);
  }

  acceptStudyPlan(planId: string): Observable<StudyPlansOverviewDto> {
    return this.http.post<StudyPlansOverviewDto>(
      `${API_ROUTES.meStudyPlans}/${encodeURIComponent(planId)}/accept`,
      {},
    );
  }

  toggleStudyPlanItem(itemId: string): Observable<StudyPlanItemDto> {
    return this.http.post<StudyPlanItemDto>(
      `${API_ROUTES.meStudyPlans}/items/${encodeURIComponent(itemId)}/toggle`,
      {},
    );
  }

  // --- AI Speaking Coach / Pronunciation (#90 [AI3]) ---

  listSpeakingPrompts(language: string, locale: string): Observable<readonly SpeakingPromptDto[]> {
    const params = new HttpParams().set('language', language).set('locale', locale);
    return this.http.get<readonly SpeakingPromptDto[]>(`${API_ROUTES.aiSpeechAttempts}/prompts`, { params });
  }

  listSpeechAttempts(limit = 20): Observable<readonly SpeechAttemptSummaryDto[]> {
    const params = new HttpParams().set('limit', String(limit));
    return this.http.get<readonly SpeechAttemptSummaryDto[]>(API_ROUTES.aiSpeechAttempts, { params });
  }

  createSpeechAttempt(request: CreateSpeechAttemptRequest): Observable<SpeechAttemptDto> {
    return this.http.post<SpeechAttemptDto>(API_ROUTES.aiSpeechAttempts, request);
  }

  getSpeechAttempt(attemptId: string): Observable<SpeechAttemptDto> {
    return this.http.get<SpeechAttemptDto>(`${API_ROUTES.aiSpeechAttempts}/${encodeURIComponent(attemptId)}`);
  }

  deleteSpeechAttemptAudio(attemptId: string): Observable<SpeechAttemptDto> {
    return this.http.delete<SpeechAttemptDto>(`${API_ROUTES.aiSpeechAttempts}/${encodeURIComponent(attemptId)}/audio`);
  }

  // --- Onboarding AI Placement Test ---

  getPlacementTest(targetLanguage: string, instructionLocale: string): Observable<PlacementTestDto> {
    const params = new HttpParams()
      .set('targetLanguage', targetLanguage)
      .set('instructionLocale', instructionLocale);
    return this.http.get<PlacementTestDto>(API_ROUTES.aiPlacementTest, { params });
  }

  evaluatePlacementTest(request: EvaluatePlacementRequest): Observable<PlacementEvaluationResultDto> {
    return this.http.post<PlacementEvaluationResultDto>(`${API_ROUTES.aiPlacementTest}/evaluate`, request);
  }

  // --- Quota & Safety (#38, #115) ---

  getQuota(agentKey = 'translator'): Observable<AiQuotaSummaryDto> {
    const params = new HttpParams().set('agentKey', agentKey);
    return this.http.get<AiQuotaSummaryDto>(API_ROUTES.aiQuota, { params });
  }

  submitReport(request: SubmitAiReportRequest): Observable<AiReportDto> {
    return this.http.post<AiReportDto>(API_ROUTES.aiReports, request);
  }
}
