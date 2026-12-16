import { rxResource } from '@angular/core/rxjs-interop';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, OnDestroy, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiQuotaSummaryDto,
  SpeakingPromptDto,
  SpeechAttemptDto,
  SpeechAttemptSummaryDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiToolsNav } from '../components/ai-tools-nav';

type RecorderStatus = 'idle' | 'recording' | 'ready' | 'submitting';

@Component({
  selector: 'll-ai-speaking-page',
  imports: [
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
export class AiSpeakingPage implements OnInit, OnDestroy {
  private readonly sessionStore = inject(SessionStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );

  private readonly content = rxResource({
    params: () => this.language() ? { language: this.language(), locale: this.i18n.locale() } : undefined,
    stream: ({ params }) => this.aiApi.listSpeakingPrompts(params.language, params.locale),
  });
  protected readonly prompts = computed<readonly SpeakingPromptDto[]>(() => this.content.hasValue() ? this.content.value() : []);
  protected readonly selectedPrompt = linkedSignal<SpeakingPromptDto | null>(() => this.prompts()[0] ?? null);
  protected readonly recentAttempts = signal<readonly SpeechAttemptSummaryDto[]>([]);
  protected readonly activeAttempt = signal<SpeechAttemptDto | null>(null);
  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);

  protected readonly consentGranted = signal(false);
  protected readonly recorderStatus = signal<RecorderStatus>('idle');
  protected readonly recordingSeconds = signal(0);
  protected readonly micDenied = signal(false);
  protected readonly textFallbackMode = signal(false);
  protected readonly textFallbackInput = signal('');

  protected readonly draftAudioBlob = signal<Blob | null>(null);
  protected readonly draftAudioUrl = signal<string | null>(null);
  protected readonly draftMimeType = signal<string>('audio/webm');

  private readonly historyLoading = signal(false);
  protected readonly loading = computed(() => this.historyLoading() || this.content.isLoading());
  protected readonly deletingAudio = signal(false);
  private readonly commandError = signal<string | null>(null);
  protected readonly errorMessage = computed(() => this.commandError() ??
    (this.content.error() ? this.i18n.translate('common.errorGeneric') : null));
  protected readonly errorTraceId = signal<string | null>(null);
  protected readonly infoBanner = signal<string | null>(null);

  private mediaRecorder: MediaRecorder | null = null;
  private mediaStream: MediaStream | null = null;
  private recordedChunks: Blob[] = [];
  private timerHandle: ReturnType<typeof setInterval> | null = null;

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

  ngOnInit(): void {
    void this.loadInitialData();
  }

  ngOnDestroy(): void {
    if (this.mediaRecorder) {
      this.mediaRecorder.ondataavailable = null;
      this.mediaRecorder.onstop = null;
      if (this.mediaRecorder.state !== 'inactive') {
        try {
          this.mediaRecorder.stop();
        } catch {
          // ignore MediaRecorder stop errors during teardown
        }
      }
      this.mediaRecorder = null;
    }
    this.stopMediaTracks();
    this.clearDraftAudio();
  }

  protected selectPrompt(prompt: SpeakingPromptDto): void {
    this.selectedPrompt.set(prompt);
    this.clearDraftAudio();
    this.textFallbackInput.set('');
    this.commandError.set(null);
  }

  protected onConsentChange(event: Event): void {
    this.consentGranted.set((event.target as HTMLInputElement).checked);
  }

  protected onTextFallbackInput(event: Event): void {
    this.textFallbackInput.set((event.target as HTMLInputElement).value);
  }

  protected async onStartRecording(): Promise<void> {
    if (!this.consentGranted()) {
      this.commandError.set(this.i18n.translate('ai.speakingConsentError'));
      return;
    }

    this.commandError.set(null);
    this.infoBanner.set(null);
    this.micDenied.set(false);

    if (typeof navigator === 'undefined' || !navigator.mediaDevices?.getUserMedia || typeof MediaRecorder === 'undefined') {
      this.micDenied.set(true);
      this.textFallbackMode.set(true);
      return;
    }

    try {
      // Replacing local draft before sending (#90 acceptance criterion)
      this.clearDraftAudio();

      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      this.mediaStream = stream;
      const mimeType = MediaRecorder.isTypeSupported('audio/webm;codecs=opus')
        ? 'audio/webm;codecs=opus'
        : MediaRecorder.isTypeSupported('audio/webm')
          ? 'audio/webm'
          : 'audio/mp4';

      this.draftMimeType.set(mimeType);
      this.recordedChunks = [];
      this.mediaRecorder = new MediaRecorder(stream, { mimeType });

      this.mediaRecorder.ondataavailable = (ev: BlobEvent) => {
        if (ev.data.size > 0) {
          this.recordedChunks.push(ev.data);
        }
      };

      this.mediaRecorder.onstop = () => {
        const blob = new Blob(this.recordedChunks, { type: this.draftMimeType() });
        this.setDraftBlob(blob);
        this.recorderStatus.set('ready');
        this.stopMediaTracks();
      };

      this.mediaRecorder.start();
      this.recordingSeconds.set(0);
      this.recorderStatus.set('recording');
      this.timerHandle = setInterval(() => {
        this.recordingSeconds.update((s) => s + 1);
      }, 1000);
    } catch {
      // Microphone permission denied -> explain how to continue via text (#90 acceptance criterion)
      this.micDenied.set(true);
      this.textFallbackMode.set(true);
      this.recorderStatus.set('idle');
      this.stopMediaTracks();
    }
  }

  protected onStopRecording(): void {
    if (this.mediaRecorder && this.mediaRecorder.state === 'recording') {
      this.mediaRecorder.stop();
    }
    this.clearTimer();
  }

  protected onDiscardDraft(): void {
    this.clearDraftAudio();
    this.recorderStatus.set('idle');
  }

  protected async onSubmitVoiceAttempt(): Promise<void> {
    const prompt = this.selectedPrompt();
    const blob = this.draftAudioBlob();
    if (!prompt || !blob || this.recorderStatus() === 'submitting') {
      return;
    }

    if (!this.consentGranted()) {
      this.commandError.set(this.i18n.translate('ai.speakingConsentError'));
      return;
    }

    this.recorderStatus.set('submitting');
    this.commandError.set(null);
    this.errorTraceId.set(null);

    try {
      const audioBase64 = await this.blobToBase64(blob);
      const result = await firstValueFrom(
        this.aiApi.createSpeechAttempt({
          expectedText: prompt.targetText,
          promptId: prompt.id,
          targetLanguage: prompt.targetLanguage,
          instructionLocale: this.i18n.locale(),
          levelCode: prompt.levelCode,
          consentGranted: true,
          audioBase64,
          audioContentType: this.draftMimeType(),
        }),
      );
      this.activeAttempt.set(result);
      this.clearDraftAudio();
      this.recorderStatus.set('idle');
      void this.refreshHistory();
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
      this.recorderStatus.set('ready');
    }
  }

  protected async onSubmitTextFallback(): Promise<void> {
    const prompt = this.selectedPrompt();
    const typed = this.textFallbackInput().trim();
    if (!prompt || !typed || this.recorderStatus() === 'submitting') {
      return;
    }

    this.recorderStatus.set('submitting');
    this.commandError.set(null);
    this.errorTraceId.set(null);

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
      this.activeAttempt.set(result);
      this.textFallbackInput.set('');
      this.recorderStatus.set('idle');
      void this.refreshHistory();
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
      this.recorderStatus.set('idle');
    }
  }

  protected async onSelectAttempt(summary: SpeechAttemptSummaryDto): Promise<void> {
    this.commandError.set(null);
    try {
      const detail = await firstValueFrom(this.aiApi.getSpeechAttempt(summary.id));
      this.activeAttempt.set(detail);
    } catch (err: unknown) {
      this.applyError(err);
    }
  }

  protected async onDeleteStoredAudio(attempt: SpeechAttemptDto): Promise<void> {
    if (this.deletingAudio() || !attempt.hasAudio) {
      return;
    }

    this.deletingAudio.set(true);
    this.commandError.set(null);
    try {
      const updated = await firstValueFrom(this.aiApi.deleteSpeechAttemptAudio(attempt.id));
      this.activeAttempt.set(updated);
      this.infoBanner.set(this.i18n.translate('ai.speakingAudioDeletedNotice'));
      void this.refreshHistory();
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.deletingAudio.set(false);
    }
  }

  protected setDraftBlob(blob: Blob): void {
    this.clearDraftAudio();
    this.draftAudioBlob.set(blob);
    if (typeof URL !== 'undefined' && typeof URL.createObjectURL === 'function') {
      this.draftAudioUrl.set(URL.createObjectURL(blob));
    }
  }

  private clearDraftAudio(): void {
    const prevUrl = this.draftAudioUrl();
    if (prevUrl && typeof URL !== 'undefined' && typeof URL.revokeObjectURL === 'function') {
      URL.revokeObjectURL(prevUrl);
    }
    this.draftAudioBlob.set(null);
    this.draftAudioUrl.set(null);
  }

  private stopMediaTracks(): void {
    this.clearTimer();
    if (this.mediaStream) {
      this.mediaStream.getTracks().forEach((t) => t.stop());
      this.mediaStream = null;
    }
  }

  private clearTimer(): void {
    if (this.timerHandle !== null) {
      clearInterval(this.timerHandle);
      this.timerHandle = null;
    }
  }

  private blobToBase64(blob: Blob): Promise<string> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onloadend = () => {
        const result = typeof reader.result === 'string' ? reader.result : '';
        const idx = result.indexOf(',');
        resolve(idx >= 0 ? result.slice(idx + 1) : result);
      };
      reader.onerror = () => reject(new Error('Failed to read audio recording.'));
      reader.readAsDataURL(blob);
    });
  }

  private async loadInitialData(): Promise<void> {
    this.historyLoading.set(true);
    try {
      const [attempts] = await Promise.all([
        firstValueFrom(this.aiApi.listSpeechAttempts(20)),
        this.loadQuota(),
      ]);
      this.recentAttempts.set(attempts);
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.historyLoading.set(false);
    }
  }

  private async refreshHistory(): Promise<void> {
    try {
      const attempts = await firstValueFrom(this.aiApi.listSpeechAttempts(20));
      this.recentAttempts.set(attempts);
    } catch {
      // Non-blocking history refresh
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('speaking-coach'));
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
}
