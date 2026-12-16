import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import * as signalR from '@microsoft/signalr';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiConversationSummaryDto,
  AiMessageDto,
  AiQuotaSummaryDto,
  CefrLevel,
  SendTutorMessageResponse,
  TutorMode,
  TutorVocabItemDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
import { API_ROUTES } from '../../../core/constants/api-routes';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, SessionStore } from '../../../core/session/session.store';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { UiAlert, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiRagWorkflowPanelComponent } from '../components/ai-rag-workflow-panel';
import { AiToolsNav } from '../components/ai-tools-nav';


@Component({
  selector: 'll-ai-tutor-page',
  imports: [
    AiRagWorkflowPanelComponent,
    AiToolsNav,
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiIcon,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './ai-tutor-page.html',
})
export class AiTutorPage implements OnInit, OnDestroy {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly aiApi = inject(AiApiService);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  private readonly router = inject(Router);
  protected readonly sessionStore = inject(SessionStore);

  private hubConnection: signalR.HubConnection | null = null;
  private activeStreamSub: signalR.ISubscription<unknown> | null = null;
  private activeStreamReject: ((reason?: unknown) => void) | null = null;

  protected readonly modes = this.languageStore.tutorModes;
  protected readonly levels = this.languageStore.levels;
  protected readonly specialChars = computed(() => this.languageStore.findByCode(
    this.language(),
  ).specialChars);

  protected readonly selectedMode = optionSelection(this.modes);
  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly settingsMenuOpen = signal(false);
  protected readonly showDiacritics = signal(false);

  protected readonly canUseTutor = computed(() => this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiTutor));

  protected readonly canUseGenerator = computed(
    () =>
      !this.sessionStore.isAuthenticated() ||
      this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiExerciseGenerator),
  );

  protected readonly learnerFirstName = computed(() => {
    const raw = this.sessionStore.user()?.displayName?.trim() ?? '';
    return raw ? raw.split(/\s+/)[0] : '';
  });

  protected readonly conversations = signal<readonly AiConversationSummaryDto[]>([]);
  protected readonly activeConversation = signal<AiConversationSummaryDto | null>(null);
  protected readonly messages = signal<readonly AiMessageDto[]>([]);
  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);

  protected readonly loadingList = signal(false);
  protected readonly loadingMessages = signal(false);
  protected readonly sending = signal(false);
  protected readonly streamingText = signal('');
  protected readonly draftText = signal('');

  protected readonly errorMessage = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly infoBanner = signal<string | null>(null);
  protected readonly savedTerms = signal<ReadonlySet<string>>(new Set());
  protected readonly reportedTraceIds = signal<ReadonlySet<string>>(new Set());

  protected readonly latestAssistantMessage = computed<AiMessageDto | null>(() => {
    const list = this.messages();
    for (let i = list.length - 1; i >= 0; i--) {
      if (list[i].role === 'Assistant' && list[i].state === 'Completed') {
        return list[i];
      }
    }
    return null;
  });

  protected readonly activeTips = computed<readonly string[]>(
    () => this.latestAssistantMessage()?.tips ?? [],
  );

  protected readonly activeVocabulary = computed<readonly TutorVocabItemDto[]>(
    () => this.latestAssistantMessage()?.usefulVocabulary ?? [],
  );

  protected readonly followUpPrompts = computed<readonly string[]>(
    () => this.latestAssistantMessage()?.followUpPrompts ?? [],
  );

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

  protected readonly starterChips = computed(() => this.language() !== 'es' ? [] : [
    {
      id: 'grammar',
      label: this.i18n.translate('ai.tutorChipGrammar'),
      prompt:
        this.i18n.locale() === 'en'
          ? 'Can you explain the difference between ser and estar with short Spanish examples?'
          : 'Поясни різницю між ser і estar з короткими прикладами іспанською.',
      mode: 'grammar' as TutorMode,
    },
    {
      id: 'conversation',
      label: this.i18n.translate('ai.tutorChipConversation'),
      prompt: '¡Hola! Quiero practicar una conversación sobre mi día en español.',
      mode: 'conversation' as TutorMode,
    },
    {
      id: 'correction',
      label: this.i18n.translate('ai.tutorChipCorrection'),
      prompt: 'Hola, soy en Madrid hoy y quiero pedir un café. ¿Está correcto?',
      mode: 'correction' as TutorMode,
    },
  ].filter(chip => this.modes().includes(chip.mode)));

  ngOnInit(): void {
    if (this.canUseTutor()) void this.loadInitialData();
  }

  ngOnDestroy(): void {
    this.stopGeneration();
    void this.hubConnection?.stop();
  }

  protected stopGeneration(): void {
    if (this.activeStreamSub) {
      this.activeStreamSub.dispose();
      this.activeStreamSub = null;
    }
    if (this.activeStreamReject) {
      const rejectFn = this.activeStreamReject;
      this.activeStreamReject = null;
      rejectFn('STREAM_CANCELLED');
    }
    if (this.sending()) {
      this.sending.set(false);
      this.streamingText.set('');
    }
  }

  protected async onNewConversation(): Promise<void> {
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.infoBanner.set(null);
    try {
      const created = await firstValueFrom(
        this.aiApi.createConversation({
          targetLanguage: this.language(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.selectedLevel(),
          mode: this.selectedMode(),
        }),
      );
      this.conversations.update((items) => [created, ...items]);
      this.activeConversation.set(created);
      this.messages.set([]);
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected async onSelectConversation(conv: AiConversationSummaryDto): Promise<void> {
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.activeConversation.set(conv);
    this.loadingMessages.set(true);
    try {
      const detail = await firstValueFrom(this.aiApi.getConversationMessages(conv.id));
      this.activeConversation.set(detail.conversation);
      this.messages.set(detail.messages);
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.loadingMessages.set(false);
    }
  }

  protected async onDeleteConversation(conv: AiConversationSummaryDto, event: Event): Promise<void> {
    event.stopPropagation();
    this.errorMessage.set(null);
    try {
      await firstValueFrom(this.aiApi.deleteConversation(conv.id));
      this.conversations.update((items) => items.filter((c) => c.id !== conv.id));
      if (this.activeConversation()?.id === conv.id) {
        const remaining = this.conversations();
        if (remaining.length > 0) {
          await this.onSelectConversation(remaining[0]);
        } else {
          this.activeConversation.set(null);
          this.messages.set([]);
        }
      }
      this.infoBanner.set(this.i18n.translate('ai.tutorDeleted'));
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected async onUseStarterChip(prompt: string, mode: TutorMode): Promise<void> {
    this.selectedMode.set(mode);
    this.draftText.set(prompt);
    await this.onSendMessage();
  }

  protected onGoToGenerator(): void {
    void this.router.navigate(['/app/ai/generator']);
  }

  protected appendSpecialChar(ch: string): void {
    this.draftText.update((current) => current + ch);
  }

  protected onToggleSettingsMenu(): void {
    this.settingsMenuOpen.update((open) => !open);
  }

  protected onSelectMode(mode: TutorMode): void {
    this.selectedMode.set(mode);
    this.settingsMenuOpen.set(false);
  }

  protected onSelectLevel(level: CefrLevel): void {
    this.selectedLevel.set(level);
  }

  protected onToggleDiacritics(): void {
    this.showDiacritics.update((v) => !v);
  }

  protected onDraftInput(event: Event): void {
    const target = event.target as HTMLTextAreaElement;
    this.draftText.set(target.value);
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      void this.onSendMessage();
    }
  }

  protected async onSendMessage(retryMessage?: AiMessageDto): Promise<void> {
    if (this.sending()) {
      return;
    }

    const content = retryMessage ? retryMessage.content : this.draftText().trim();
    if (!content) {
      return;
    }

    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.infoBanner.set(null);
    this.sending.set(true);

    const clientMessageId = retryMessage?.clientMessageId || this.createClientMessageId();

    try {
      let conv = this.activeConversation();
      if (!conv) {
        conv = await firstValueFrom(
          this.aiApi.createConversation({
            targetLanguage: this.language(),
            instructionLocale: this.i18n.locale(),
            levelCode: this.selectedLevel(),
            mode: this.selectedMode(),
          }),
        );
        this.activeConversation.set(conv);
        this.conversations.update((items) => [conv!, ...items]);
      }

      if (!retryMessage) {
        this.draftText.set('');
      }

      this.streamingText.set('');
      const streamedResponse = await this.tryStreamViaSignalR(conv.id, content, clientMessageId);
      const response =
        streamedResponse ??
        (await firstValueFrom(
          this.aiApi.sendTutorMessage(conv.id, { content, clientMessageId }),
        ));

      this.streamingText.set('');
      this.activeConversation.set(response.conversation);
      this.conversations.update((items) => [
        response.conversation,
        ...items.filter((c) => c.id !== response.conversation.id),
      ]);

      this.messages.update((existing) => {
        const filtered = existing.filter(
          (m) => m.id !== response.userMessage.id && m.id !== response.assistantMessage.id,
        );
        return [...filtered, response.userMessage, response.assistantMessage].sort(
          (a, b) => a.sequence - b.sequence,
        );
      });

      void this.loadQuota();
    } catch (err: unknown) {
      if (err === 'STREAM_CANCELLED') {
        return;
      }
      this.applyError(err);
      // Reload conversation to display server-persisted Failed message with Retry button (#40)
      const current = this.activeConversation();
      if (current) {
        try {
          const refreshed = await firstValueFrom(this.aiApi.getConversationMessages(current.id));
          this.messages.set(refreshed.messages);
        } catch {
          // Keep current state if refresh fails
        }
      }
    } finally {
      this.activeStreamSub = null;
      this.streamingText.set('');
      this.sending.set(false);
    }
  }

  private async ensureHubConnected(): Promise<signalR.HubConnection | null> {
    const token = this.sessionStore.accessToken();
    if (!token || typeof window === 'undefined') {
      return null;
    }

    if (this.hubConnection && this.hubConnection.state === signalR.HubConnectionState.Connected) {
      return this.hubConnection;
    }

    try {
      const conn = new signalR.HubConnectionBuilder()
        .withUrl(API_ROUTES.aiHub, {
          accessTokenFactory: () => this.sessionStore.accessToken() ?? '',
        })
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      await conn.start();
      this.hubConnection = conn;
      return conn;
    } catch {
      return null;
    }
  }

  private async tryStreamViaSignalR(
    conversationId: string,
    content: string,
    clientMessageId: string,
  ): Promise<SendTutorMessageResponse | null> {
    const conn = await this.ensureHubConnected();
    if (!conn) {
      return null;
    }

    interface HubChunk {
      type: 'delta' | 'completed' | 'error';
      delta?: string;
      response?: SendTutorMessageResponse;
      errorMessage?: string;
    }

    return await new Promise<SendTutorMessageResponse | null>((resolve, reject) => {
      let completedResponse: SendTutorMessageResponse | null = null;
      let settled = false;
      const finishResolve = (val: SendTutorMessageResponse | null) => {
        if (settled) return;
        settled = true;
        this.activeStreamReject = null;
        this.activeStreamSub = null;
        resolve(val);
      };
      const finishReject = (err: unknown) => {
        if (settled) return;
        settled = true;
        this.activeStreamReject = null;
        this.activeStreamSub = null;
        reject(err);
      };
      this.activeStreamReject = finishReject;
      const stream = conn.stream<HubChunk>('StreamReply', conversationId, content, clientMessageId);

      this.activeStreamSub = stream.subscribe({
        next: (chunk) => {
          if (chunk.type === 'delta' && chunk.delta) {
            this.streamingText.update((prev) => prev + chunk.delta);
          } else if (chunk.type === 'completed' && chunk.response) {
            completedResponse = chunk.response;
          } else if (chunk.type === 'error') {
            finishReject(new Error(chunk.errorMessage || 'AI stream error'));
          }
        },
        complete: () => {
          if (completedResponse) {
            finishResolve(completedResponse);
          } else {
            finishReject('STREAM_CANCELLED');
          }
        },
        error: () => {
          // Fall back seamlessly to REST endpoint on transport drop
          finishResolve(null);
        },
      });
    });
  }

  protected async onSaveVocabItem(item: TutorVocabItemDto): Promise<void> {
    if (this.savedTerms().has(item.term)) {
      return;
    }

    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: this.language(),
          lemma: item.term,
          translation: item.translation,
          example: item.example ?? null,
          levelCode: this.activeConversation()?.levelCode ?? this.selectedLevel(),
        }),
      );
      this.savedTerms.update((set) => {
        const next = new Set(set);
        next.add(item.term);
        return next;
      });
      this.infoBanner.set(this.i18n.translate('ai.savedToVocab', { term: item.term }));
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected async onReportMessage(msg: AiMessageDto): Promise<void> {
    if (!msg.traceId || this.reportedTraceIds().has(msg.traceId)) {
      return;
    }

    try {
      await firstValueFrom(
        this.aiApi.submitReport({
          agentKey: 'tutor',
          traceId: msg.traceId,
          reason: 'Flagged by learner from AI Tutor conversation',
          snippet: msg.content.slice(0, 200),
        }),
      );
      this.reportedTraceIds.update((set) => {
        const next = new Set(set);
        next.add(msg.traceId!);
        return next;
      });
      this.infoBanner.set(this.i18n.translate('ai.reportSubmitted'));
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  private async loadInitialData(): Promise<void> {
    this.loadingList.set(true);
    try {
      const [list] = await Promise.all([
        firstValueFrom(this.aiApi.listConversations(25)),
        this.loadQuota(),
      ]);
      this.conversations.set(list);
      if (list.length > 0) {
        await this.onSelectConversation(list[0]);
      }
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.loadingList.set(false);
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('tutor'));
      this.quota.set(q);
    } catch {
      // Non-critical quota summary badge
    }
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.errorMessage.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }

  private createClientMessageId(): string {
    return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `msg-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
  }
}
