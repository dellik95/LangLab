import { rxResource } from '@angular/core/rxjs-interop';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiMessageDto,
  AiQuotaSummaryDto,
  RoleplayScenarioDto,
  RoleplaySessionDetailDto,
  RoleplaySessionSummaryDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiToolsNav } from '../components/ai-tools-nav';


@Component({
  selector: 'll-ai-roleplay-page',
  imports: [
    AiToolsNav,
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './ai-roleplay-page.html',
})
export class AiRoleplayPage implements OnInit {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );

  protected readonly specialChars = computed(() => this.languageStore.findByCode(
    this.language(),
  ).specialChars);

  private readonly content = rxResource({
    params: () => this.language() ? { language: this.language(), locale: this.i18n.locale() } : undefined,
    stream: ({ params }) => this.aiApi.listRoleplayScenarios(params.language, params.locale),
  });
  protected readonly scenarios = computed<readonly RoleplayScenarioDto[]>(() => this.content.hasValue() ? this.content.value() : []);
  protected readonly recentSessions = signal<readonly RoleplaySessionSummaryDto[]>([]);
  protected readonly activeSession = signal<RoleplaySessionDetailDto | null>(null);
  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);

  private readonly historyLoading = signal(false);
  protected readonly loading = computed(() => this.historyLoading() || this.content.isLoading());
  protected readonly starting = signal(false);
  protected readonly sending = signal(false);
  protected readonly finishing = signal(false);
  protected readonly showDiacritics = signal(false);
  protected readonly draftText = signal('');

  private readonly commandError = signal<string | null>(null);
  protected readonly errorMessage = computed(() => this.commandError() ??
    (this.content.error() ? this.i18n.translate('common.errorGeneric') : null));
  protected readonly errorTraceId = signal<string | null>(null);

  protected readonly completedMissionsCount = computed(
    () => this.activeSession()?.missions.filter((m) => m.completed).length ?? 0,
  );

  protected readonly totalMissionsCount = computed(
    () => this.activeSession()?.missions.length ?? 0,
  );

  protected readonly followUpPrompts = computed<readonly string[]>(() => {
    const msgs = this.activeSession()?.messages ?? [];
    for (let i = msgs.length - 1; i >= 0; i--) {
      if (msgs[i].role === 'Assistant' && msgs[i].followUpPrompts.length > 0) {
        return msgs[i].followUpPrompts;
      }
    }
    return [];
  });

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

  ngOnInit(): void {
    void this.loadInitialData();
  }

  protected async onStartScenario(scenario: RoleplayScenarioDto): Promise<void> {
    if (this.starting()) return;
    this.starting.set(true);
    this.commandError.set(null);
    this.errorTraceId.set(null);
    try {
      const detail = await firstValueFrom(
        this.aiApi.startRoleplaySession({
          scenarioId: scenario.id,
          instructionLocale: this.i18n.locale(),
        }),
      );
      this.activeSession.set(detail);
      this.draftText.set('');
      await this.refreshRecentSessions();
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.starting.set(false);
    }
  }

  protected async onSelectSession(summary: RoleplaySessionSummaryDto): Promise<void> {
    this.commandError.set(null);
    this.errorTraceId.set(null);
    this.historyLoading.set(true);
    try {
      const detail = await firstValueFrom(this.aiApi.getRoleplaySession(summary.id));
      this.activeSession.set(detail);
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.historyLoading.set(false);
    }
  }

  protected onBackToScenarios(): void {
    this.activeSession.set(null);
    this.commandError.set(null);
  }

  protected appendSpecialChar(ch: string): void {
    this.draftText.update((v) => v + ch);
  }

  protected onDraftInput(event: Event): void {
    this.draftText.set((event.target as HTMLTextAreaElement).value);
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      void this.onSendTurn();
    }
  }

  protected async onSendTurn(retryMessage?: AiMessageDto): Promise<void> {
    const session = this.activeSession();
    if (!session || session.status === 'Completed' || this.sending()) {
      return;
    }

    const content = retryMessage ? retryMessage.content : this.draftText().trim();
    if (!content) {
      return;
    }

    this.sending.set(true);
    this.commandError.set(null);
    this.errorTraceId.set(null);
    const clientMessageId = retryMessage?.clientMessageId || this.createClientMessageId();

    try {
      if (!retryMessage) {
        this.draftText.set('');
      }
      const res = await firstValueFrom(
        this.aiApi.sendRoleplayMessage(session.id, { content, clientMessageId }),
      );
      this.activeSession.set(res.session);
      void this.refreshRecentSessions();
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
      try {
        const refreshed = await firstValueFrom(this.aiApi.getRoleplaySession(session.id));
        this.activeSession.set(refreshed);
      } catch {
        // Keep current view state
      }
    } finally {
      this.sending.set(false);
    }
  }

  protected async onFinishSession(): Promise<void> {
    const session = this.activeSession();
    if (!session || this.finishing()) {
      return;
    }

    this.finishing.set(true);
    this.commandError.set(null);
    this.errorTraceId.set(null);
    try {
      const completed = await firstValueFrom(this.aiApi.finishRoleplaySession(session.id));
      this.activeSession.set(completed);
      void this.refreshRecentSessions();
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.finishing.set(false);
    }
  }

  private async loadInitialData(): Promise<void> {
    this.historyLoading.set(true);
    try {
      const [sessions] = await Promise.all([
        firstValueFrom(this.aiApi.listRoleplaySessions(20)),
        this.loadQuota(),
      ]);
      this.recentSessions.set(sessions);
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.historyLoading.set(false);
    }
  }

  private async refreshRecentSessions(): Promise<void> {
    try {
      const sessions = await firstValueFrom(this.aiApi.listRoleplaySessions(20));
      this.recentSessions.set(sessions);
    } catch {
      // Non-blocking history refresh
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('roleplay'));
      this.quota.set(q);
    } catch {
      // Non-critical quota indicator
    }
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.commandError.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.commandError.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }

  private createClientMessageId(): string {
    return typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function'
      ? crypto.randomUUID()
      : `rp-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
  }
}
