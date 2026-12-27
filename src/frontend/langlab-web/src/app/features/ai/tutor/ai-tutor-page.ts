import { TutorDialog } from './tutor-dialog';
import { TutorList } from './tutor-list';
import { TutorComposer } from './tutor-composer';
import { AiMessages } from '../components/ai-messages';
import { AiQuota } from '../components/ai-quota';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TutorApi } from '../../../core/ai/tutor-api.service';
import {
  AiConversationSummaryDto,
  AiMessageDto,
  CefrLevel,
  TutorMode,
  TutorVocabItemDto,
} from '../../../core/ai/ai.models';
import {
  AI_AGENT_KEYS,
  AI_MESSAGE_ROLES,
  AI_MESSAGE_STATES,
  AI_UI_LIMITS,
  isAiAgentUnavailable,
  isTokenQuotaExhausted,
} from '../../../core/ai/ai-quota.helpers';
import { AiUnavailableBanner } from '../components/ai-unavailable-banner';
import { aiContext } from '../ai-tool';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, SessionStore } from '../../../core/session/session.store';
import { VocabularyApiService } from '../../../core/vocabulary/vocabulary-api.service';
import { UiAlert, UiIcon, UiStateBox } from '../../../shared/ui';
import { AiRagWorkflowPanelComponent } from '../components/ai-rag-workflow-panel';
import { AiToolsNav } from '../components/ai-tools-nav';


@Component({
  selector: 'll-ai-tutor-page',
  imports: [
    TutorComposer,
    TutorList,
    AiMessages,
    AiQuota,
    AiUnavailableBanner,
    AiRagWorkflowPanelComponent,
    AiToolsNav,
    TranslatePipe,
    UiAlert,
    UiIcon,
    UiStateBox,
  ],
  templateUrl: './ai-tutor-page.html',
})
export class AiTutorPage {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(TutorApi);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  private readonly context = aiContext(this.language);
  private readonly router = inject(Router);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly modes = this.languageStore.tutorModes;
  protected readonly levels = this.languageStore.levels;
  protected readonly selectedMode = optionSelection(this.modes);
  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly settingsMenuOpen = signal(false);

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

  protected readonly dialog = new TutorDialog(this.context, this.canUseTutor, () => ({
    targetLanguage: this.language(), instructionLocale: this.i18n.locale(),
    levelCode: this.selectedLevel(), mode: this.selectedMode(),
  }));
  protected readonly tokenQuotaExhausted = computed(() => isTokenQuotaExhausted(this.dialog.quota()));
  protected readonly aiUnavailable = computed(() => isAiAgentUnavailable(this.dialog.quota()));
  protected readonly infoBanner = this.context.local<string | null>(null);
  protected readonly savedTerms = this.context.local<ReadonlySet<string>>(new Set());
  protected readonly reportedTraceIds = this.context.local<ReadonlySet<string>>(new Set());

  protected readonly latestAssistantMessage = computed<AiMessageDto | null>(() => {
    const list = this.dialog.messages();
    for (let i = list.length - 1; i >= 0; i--) {
      if (list[i].role === AI_MESSAGE_ROLES.assistant && list[i].state === AI_MESSAGE_STATES.completed) {
        return list[i];
      }
    }
    return null;
  });

  protected readonly followUpPrompts = computed<readonly string[]>(
    () => this.latestAssistantMessage()?.followUpPrompts ?? [],
  );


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

  protected async onDeleteConversation(conv: AiConversationSummaryDto) {
    const current = this.context.capture();
    this.dialog.errors.clear();
    try {
      await firstValueFrom(this.aiApi.deleteConversation(conv.id));
      if (!current()) return;
      this.dialog.remove(conv.id);
      this.infoBanner.set(this.i18n.translate('ai.tutorDeleted'));
    } catch (error) {
      if (current()) this.dialog.errors.show(error);
    }
  }

  protected onUseStarterChip(prompt: string, mode: TutorMode) {
    if (this.dialog.sending() || this.tokenQuotaExhausted()) return;
    this.selectedMode.set(mode);
    this.dialog.draft.set(prompt);
    this.dialog.send();
  }

  protected onGoToGenerator(): void {
    void this.router.navigate(['/app/ai/generator']);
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

  protected async onSaveVocabItem(item: TutorVocabItemDto): Promise<void> {
    if (this.savedTerms().has(item.term)) {
      return;
    }

    const current = this.context.capture();
    try {
      await firstValueFrom(
        this.vocabApi.saveWord({
          targetLanguage: this.language(),
          lemma: item.term,
          translation: item.translation,
          example: item.example ?? null,
          levelCode: this.dialog.active()?.levelCode ?? this.selectedLevel(),
        }),
      );
      if (!current()) return;
      this.savedTerms.update((set) => {
        const next = new Set(set);
        next.add(item.term);
        return next;
      });
      this.infoBanner.set(this.i18n.translate('ai.savedToVocab', { term: item.term }));
    } catch (err: unknown) {
      if (current()) this.dialog.errors.show(err);
    }
  }

  protected async onReportMessage(msg: AiMessageDto): Promise<void> {
    if (!msg.traceId || this.reportedTraceIds().has(msg.traceId)) {
      return;
    }

    const current = this.context.capture();
    try {
      await firstValueFrom(
        this.usage.submitReport({
          agentKey: AI_AGENT_KEYS.tutor,
          traceId: msg.traceId,
          reason: 'Flagged by learner from AI Tutor conversation',
          snippet: msg.content.slice(0, AI_UI_LIMITS.tutorReportSnippetMaxChars),
        }),
      );
      if (!current()) return;
      this.reportedTraceIds.update((set) => {
        const next = new Set(set);
        next.add(msg.traceId!);
        return next;
      });
      this.infoBanner.set(this.i18n.translate('ai.reportSubmitted'));
    } catch (err: unknown) {
      if (current()) this.dialog.errors.show(err);
    }
  }
}
