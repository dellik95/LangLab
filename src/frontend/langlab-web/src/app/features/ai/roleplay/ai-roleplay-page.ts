import { ChatIntent, chatMessages } from '../chat-messages';
import { AiMessages } from '../components/ai-messages';
import { AiQuota } from '../components/ai-quota';
import { AiUnavailableBanner } from '../components/ai-unavailable-banner';
import { isAiAgentUnavailable } from '../../../core/ai/ai-quota.helpers';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { rxResource } from '@angular/core/rxjs-interop';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { Component, computed, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { RoleplayApi } from '../../../core/ai/roleplay-api.service';
import {
  AiMessageDto,
  RoleplayScenarioDto,
  RoleplaySessionDetailDto,
  RoleplaySessionSummaryDto,
} from '../../../core/ai/ai.models';
import { aiErrors } from '../ai-error';
import { aiContext, aiHistory } from '../ai-tool';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiToolsNav } from '../components/ai-tools-nav';


@Component({
  selector: 'll-ai-roleplay-page',
  imports: [
    AiMessages,
    AiQuota,
    AiUnavailableBanner,
    AiToolsNav,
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
export class AiRoleplayPage {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(RoleplayApi);
  private readonly i18n = inject(I18nStore);
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  protected readonly direction = computed(() => this.languageStore.findByCode(this.language()).writingDirection);
  private readonly context = aiContext(this.language);

  protected readonly specialChars = computed(() => this.languageStore.findByCode(
    this.language(),
  ).specialChars);

  private readonly content = rxResource({
    params: () => this.language() ? this.context.key() : undefined,
    stream: ({ params }) => this.aiApi.listRoleplayScenarios(params.language, params.locale),
  });
  protected readonly scenarios = computed<readonly RoleplayScenarioDto[]>(() => this.content.hasValue() ? this.content.value() : []);
  private readonly history = aiHistory(this.context, () => this.aiApi.listRoleplaySessions());
  protected readonly recentSessions = this.history.items;
  protected readonly activeSession = this.context.local<RoleplaySessionDetailDto | null>(null);
  private readonly quotaSource = rxResource({
    params: this.context.key,
    stream: () => this.usage.getQuota('roleplay'),
  });
  protected readonly quota = computed(() => this.quotaSource.hasValue() ? this.quotaSource.value() : null);
  protected readonly aiUnavailable = computed(() => isAiAgentUnavailable(this.quota()));

  private readonly historyLoading = this.context.local(false);
  protected readonly loading = computed(() => this.historyLoading() || this.history.loading() || this.content.isLoading());
  private readonly intent = new ChatIntent();
  private showSession(detail: RoleplaySessionDetailDto) {
    this.activeSession.set({ ...detail, messages: chatMessages(detail.conversationId, detail.messages) });
  }

  protected readonly starting = this.context.local(false);
  protected readonly sending = this.context.local(false);
  protected readonly finishing = this.context.local(false);
  protected readonly showDiacritics = this.context.local(false);
  protected readonly draftText = this.context.local('');

  protected readonly errors = aiErrors(this.context.key, () => this.content.error() ?? this.history.error());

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



  protected async onStartScenario(scenario: RoleplayScenarioDto): Promise<void> {
    if (this.starting()) return;
    this.onBackToScenarios();
    this.starting.set(true);
    this.errors.clear();
    const valid = this.context.begin();
    try {
      const detail = await firstValueFrom(
        this.aiApi.startRoleplaySession({
          scenarioId: scenario.id,
          instructionLocale: this.i18n.locale(),
        }),
      );
      if (!valid()) return;
      this.showSession(detail);
      this.draftText.set('');
      this.history.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.starting.set(false);
    }
  }

  protected async onSelectSession(summary: RoleplaySessionSummaryDto): Promise<void> {
    this.onBackToScenarios();
    this.historyLoading.set(true);
    const valid = this.context.begin();
    try {
      const detail = await firstValueFrom(this.aiApi.getRoleplaySession(summary.id));
      if (!valid()) return;
      this.showSession(detail);
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.historyLoading.set(false);
    }
  }

  protected onBackToScenarios(): void {
    this.context.cancel();
    this.sending.set(false);
    this.starting.set(false);
    this.finishing.set(false);
    this.historyLoading.set(false);
    this.intent.clear();
    this.draftText.set('');
    this.activeSession.set(null);
    this.errors.clear();
  }

  protected appendSpecialChar(ch: string): void {
    this.draftText.update((v) => v + ch);
  }

  protected onDraftInput(event: Event): void {
    this.draftText.set((event.target as HTMLTextAreaElement).value);
  }

  protected onKeyDown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey && !event.repeat && !event.isComposing) {
      event.preventDefault();
      void this.onSendTurn();
    }
  }

  protected async onSendTurn(retryMessage?: AiMessageDto): Promise<void> {
    const session = this.activeSession();
    if (!session || session.status === 'Completed' || this.sending() || this.finishing()) {
      return;
    }

    const content = retryMessage ? retryMessage.content : this.draftText().trim();
    if (!content || (retryMessage && retryMessage.conversationId !== session.conversationId)) {
      return;
    }

    this.sending.set(true);
    this.errors.clear();
    const request = this.intent.begin(session.conversationId, content, retryMessage);
    const valid = this.context.begin();
    try {
      const res = await firstValueFrom(this.aiApi.sendRoleplayMessage(session.id, request));
      if (!valid()) return;
      if (res.session.id !== session.id || res.session.conversationId !== session.conversationId) return;
      this.showSession(res.session);
      this.intent.clear();
      if (!retryMessage && this.draftText().trim() === content) this.draftText.set('');
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.sending.set(false);
    }
  }

  protected async onFinishSession(): Promise<void> {
    const session = this.activeSession();
    if (!session || this.finishing() || this.sending()) {
      return;
    }

    this.finishing.set(true);
    this.errors.clear();
    const valid = this.context.begin();
    try {
      const completed = await firstValueFrom(this.aiApi.finishRoleplaySession(session.id));
      if (!valid()) return;
      this.showSession(completed);
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.finishing.set(false);
    }
  }
}
