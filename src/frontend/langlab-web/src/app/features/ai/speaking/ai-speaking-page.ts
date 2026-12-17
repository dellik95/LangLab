import { AudioCapture } from '../../../core/speech/audio-capture';
import { AiQuota } from '../components/ai-quota';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { rxResource } from '@angular/core/rxjs-interop';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, DestroyRef, effect, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SpeakingApi } from '../../../core/ai/speaking-api.service';
import {
  SpeakingPromptDto,
  SpeechAttemptDto,
  SpeechAttemptSummaryDto,
} from '../../../core/ai/ai.models';
import { aiErrors } from '../ai-error';
import { aiContext, aiHistory } from '../ai-tool';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiToolsNav } from '../components/ai-tools-nav';


@Component({
  selector: 'll-ai-speaking-page',
  imports: [
    AiQuota,
    AiToolsNav,
    DatePipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCheckbox,
    UiIcon,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './ai-speaking-page.html',
})
export class AiSpeakingPage {
  private readonly sessionStore = inject(SessionStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(SpeakingApi);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  protected readonly direction = computed(() => this.languageStore.findByCode(this.language()).writingDirection);
  private readonly context = aiContext(this.language);

  private readonly content = rxResource({
    params: () => this.language() ? this.context.key() : undefined,
    stream: ({ params }) => this.aiApi.listSpeakingPrompts(params.language, params.locale),
  });
  protected readonly prompts = computed<readonly SpeakingPromptDto[]>(() => this.content.hasValue() ? this.content.value() : []);
  protected readonly selectedPrompt = linkedSignal<SpeakingPromptDto | null>(() => this.prompts()[0] ?? null);
  private readonly history = aiHistory(this.context, () => this.aiApi.listSpeechAttempts());
  protected readonly recentAttempts = this.history.items;
  protected readonly activeAttempt = this.context.local<SpeechAttemptDto | null>(null);
  private readonly quotaSource = rxResource({
    params: this.context.key,
    stream: () => this.usage.getQuota('speaking-coach'),
  });
  protected readonly quota = computed(() => this.quotaSource.hasValue() ? this.quotaSource.value() : null);

  protected readonly consentGranted = this.context.local(false);
  protected readonly capture = new AudioCapture();
  private readonly submitting = this.context.local(false);
  protected readonly recorderStatus = computed(() => this.submitting() ? 'submitting' : this.capture.state());
  protected readonly textFallbackMode = this.context.local(false);
  protected readonly textFallbackInput = this.context.local('');
  protected readonly loading = computed(() => this.history.loading() || this.content.isLoading());
  protected readonly deletingAudio = this.context.local(false);
  protected readonly errors = aiErrors(this.context.key, () => this.content.error() ?? this.history.error());
  protected readonly infoBanner = this.context.local<string | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.capture.dispose());
    effect(() => {
      this.context.key();
      untracked(() => this.capture.reset());
    });
    effect(() => {
      if (this.capture.state() === 'error') this.textFallbackMode.set(true);
    });
  }

  protected selectPrompt(prompt: SpeakingPromptDto) {
    this.context.cancel();
    this.submitting.set(false);
    this.deletingAudio.set(false);
    this.selectedPrompt.set(prompt);
    this.activeAttempt.set(null);
    this.capture.reset();
    this.textFallbackInput.set('');
    this.errors.clear();
  }

  protected onConsentChange(granted: boolean) {
    this.consentGranted.set(granted);
    if (!granted) this.capture.reset();
  }

  protected onTextFallbackInput(event: Event): void {
    this.textFallbackInput.set((event.target as HTMLInputElement).value);
  }

  protected onStartRecording() {
    if (!this.consentGranted() || this.submitting()) return;
    this.errors.clear();
    this.infoBanner.set(null);
    void this.capture.start();
  }

  protected async onSubmitVoiceAttempt(): Promise<void> {
    const prompt = this.selectedPrompt();
    const blob = this.capture.blob();
    if (!prompt || !blob || this.recorderStatus() === 'submitting') {
      return;
    }

    if (!this.consentGranted()) {
      this.errors.validation('ai.speakingConsentError');
      return;
    }

    if (this.deletingAudio()) return;
    this.submitting.set(true);
    this.errors.clear();

    const valid = this.context.begin();
    try {
      const data = await this.capture.read();
      if (!data || !valid() || !this.consentGranted() || blob !== this.capture.blob()) return;
      const audioBase64 = data.slice(data.indexOf(',') + 1);
      const result = await firstValueFrom(
        this.aiApi.createSpeechAttempt({
          expectedText: prompt.targetText,
          promptId: prompt.id,
          targetLanguage: prompt.targetLanguage,
          instructionLocale: this.i18n.locale(),
          levelCode: prompt.levelCode,
          consentGranted: true,
          audioBase64,
          audioContentType: blob.type,
        }),
      );
      if (!valid()) return;
      this.activeAttempt.set(result);
      this.capture.reset();
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.submitting.set(false);
    }
  }

  protected async onSubmitTextFallback(): Promise<void> {
    if (this.capture.state() === 'recording' || this.capture.state() === 'requesting') return;
    const prompt = this.selectedPrompt();
    const typed = this.textFallbackInput().trim();
    if (!prompt || !typed || this.recorderStatus() === 'submitting') {
      return;
    }

    if (this.deletingAudio()) return;
    this.submitting.set(true);
    this.errors.clear();

    const valid = this.context.begin();
    try {
      const result = await firstValueFrom(
        this.aiApi.createSpeechAttempt({
          expectedText: prompt.targetText,
          promptId: prompt.id,
          targetLanguage: prompt.targetLanguage,
          instructionLocale: this.i18n.locale(),
          levelCode: prompt.levelCode,
          consentGranted: this.consentGranted(),
          spokenTranscriptHint: typed,
        }),
      );
      if (!valid()) return;
      this.activeAttempt.set(result);
      this.textFallbackInput.set('');
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.submitting.set(false);
    }
  }

  protected async onSelectAttempt(summary: SpeechAttemptSummaryDto): Promise<void> {
    this.errors.clear();
    if (this.submitting() || this.deletingAudio()) return;
    const valid = this.context.begin();
    try {
      const detail = await firstValueFrom(this.aiApi.getSpeechAttempt(summary.id));
      if (!valid()) return;
      this.activeAttempt.set(detail);
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    }
  }

  protected async onDeleteStoredAudio(attempt: SpeechAttemptDto): Promise<void> {
    if (this.submitting() || this.deletingAudio() || !attempt.hasAudio) {
      return;
    }

    this.deletingAudio.set(true);
    this.errors.clear();
    const valid = this.context.begin();
    try {
      const updated = await firstValueFrom(this.aiApi.deleteSpeechAttemptAudio(attempt.id));
      if (!valid()) return;
      this.activeAttempt.set(updated);
      this.infoBanner.set(this.i18n.translate('ai.speakingAudioDeletedNotice'));
      this.history.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.deletingAudio.set(false);
    }
  }
}
