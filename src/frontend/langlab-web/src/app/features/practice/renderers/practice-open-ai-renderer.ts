import { Component, computed, input, OnDestroy, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ExerciseTypeValue } from '../../../core/practice/practice.models';
import { UiBadge, UiSpeakButton } from '../../../shared/ui';

export interface OpenAiAnswerDraft {
  readonly text: string;
  readonly audioBase64?: string | null;
  readonly audioContentType?: string | null;
  readonly consentGranted: boolean;
}

@Component({
  selector: 'll-practice-open-ai-renderer',
  host: { class: 'block space-y-4' },
  imports: [TranslatePipe, UiBadge, UiSpeakButton],
  template: `
    <!-- Context Card -->
    @if (exerciseType() === 'RoleplayPrompt' && npcLine()) {
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-pastel-lavender)] p-4 sm:p-5 space-y-2">
        <div class="flex items-center justify-between gap-2">
          <ll-badge tone="primary">{{ 'practice.roleplayPartnerLabel' | t }}</ll-badge>
          <ll-speak-button [text]="npcLine()!" [lang]="targetLanguage()" />
        </div>
        <p class="text-sm sm:text-base font-bold text-[var(--color-text-primary)] leading-relaxed" [attr.lang]="targetLanguage()">
          {{ npcLine() }}
        </p>
      </div>
    } @else if (exerciseType() === 'FreeWriting' && taskDetails()) {
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-pastel-lavender)] p-4 text-sm text-[var(--color-text-primary)] leading-relaxed">
        {{ taskDetails() }}
      </div>
    } @else if (exerciseType() === 'SpokenResponse' && targetPhrase()) {
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-pastel-lavender)] p-4 sm:p-5 space-y-2.5">
        <div class="flex items-center justify-between gap-2">
          <span class="text-xs font-bold uppercase tracking-wider text-[var(--color-text-secondary)]">
            {{ 'practice.spokenPhraseLabel' | t }}
          </span>
          <ll-speak-button [text]="targetPhrase()!" [lang]="targetLanguage()" variant="pill" [label]="'lesson.listen' | t" />
        </div>
        <p class="text-base sm:text-lg font-extrabold text-[var(--color-text-primary)]" [attr.lang]="targetLanguage()">
          {{ targetPhrase() }}
        </p>
      </div>
    }

    <!-- Spoken Response Recorder + Explicit GDPR Consent -->
    @if (exerciseType() === 'SpokenResponse') {
      <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-subtle)]/60 p-4 space-y-3">
        <label class="flex items-start gap-2.5 text-xs text-[var(--color-text-primary)] cursor-pointer">
          <input
            type="checkbox"
            [disabled]="disabled()"
            [checked]="draft().consentGranted"
            (change)="onConsentChange($any($event.target).checked)"
            class="mt-0.5 h-4 w-4 rounded border-[var(--color-border)] accent-[var(--color-primary)]"
          />
          <span>{{ 'practice.spokenVoiceConsent' | t }}</span>
        </label>

        <div class="flex flex-wrap items-center gap-3">
          @if (!recording()) {
            <button
              type="button"
              [disabled]="disabled() || !draft().consentGranted"
              (click)="startRecording()"
              class="inline-flex items-center gap-2 rounded-xl bg-[var(--color-primary)] px-4 py-2 text-xs font-bold text-white hover:opacity-95 disabled:opacity-45 cursor-pointer"
            >
              <span aria-hidden="true">🎙️</span>
              <span>{{ 'practice.startRecordingBtn' | t }}</span>
            </button>
          } @else {
            <button
              type="button"
              (click)="stopRecording()"
              class="inline-flex items-center gap-2 rounded-xl bg-[var(--color-danger)] px-4 py-2 text-xs font-bold text-white cursor-pointer"
            >
              <span aria-hidden="true">⏹</span>
              <span>{{ 'practice.stopRecordingBtn' | t }}</span>
            </button>
          }

          @if (draft().audioBase64) {
            <span class="text-xs font-bold text-[var(--color-success)]">
              ✓ {{ 'practice.audioRecordedReady' | t }}
            </span>
          }

          @if (micError()) {
            <span class="text-xs font-semibold text-[var(--color-danger)]">
              {{ micError()! | t }}
            </span>
          }
        </div>
      </div>
    }

    <!-- Text Composer (primary for FreeWriting/RoleplayPrompt, accessible fallback for SpokenResponse) -->
    <div class="space-y-1.5">
      <div class="flex items-center justify-between gap-2">
        <label for="open-ai-textarea" class="text-xs font-bold text-[var(--color-text-secondary)]">
          {{
            exerciseType() === 'SpokenResponse'
              ? ('practice.spokenTextFallbackLabel' | t)
              : ('practice.openAiAnswerLabel' | t)
          }}
        </label>
        <span class="text-[11px] font-semibold text-[var(--color-text-muted)]">
          {{ wordCount() }} {{ 'practice.wordsLabel' | t }}
          @if (minWords() > 0) {
            · min {{ minWords() }}
          }
        </span>
      </div>

      <textarea
        id="open-ai-textarea"
        rows="4"
        [disabled]="disabled()"
        [attr.lang]="targetLanguage()"
        [value]="draft().text"
        (input)="onTextInput($any($event.target).value)"
        [placeholder]="'practice.openAiAnswerPlaceholder' | t"
        class="w-full rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-3 text-sm text-[var(--color-text-primary)] focus:border-[var(--color-primary)] focus:outline-none disabled:opacity-60"
      ></textarea>
    </div>
  `,
})
export class PracticeOpenAiRenderer implements OnDestroy {
  readonly exerciseType = input.required<ExerciseTypeValue>();
  readonly payload = input.required<Record<string, unknown>>();
  readonly targetLanguage = input<string>('es');
  readonly disabled = input<boolean>(false);
  readonly draft = input.required<OpenAiAnswerDraft>();
  readonly draftChange = output<OpenAiAnswerDraft>();

  protected readonly recording = signal(false);
  protected readonly micError = signal<string | null>(null);

  private mediaRecorder: MediaRecorder | null = null;
  private recordedChunks: Blob[] = [];

  protected readonly npcLine = computed(() => {
    const p = this.payload();
    return typeof p['npcLine'] === 'string'
      ? p['npcLine']
      : typeof p['scenarioContext'] === 'string'
        ? p['scenarioContext']
        : null;
  });

  protected readonly taskDetails = computed(() => {
    const p = this.payload();
    return typeof p['taskDetails'] === 'string' ? p['taskDetails'] : null;
  });

  protected readonly targetPhrase = computed(() => {
    const p = this.payload();
    return typeof p['targetPhrase'] === 'string' ? p['targetPhrase'] : null;
  });

  protected readonly minWords = computed(() => {
    const raw = Number(this.payload()['minWords'] ?? 0);
    return Number.isFinite(raw) && raw > 0 ? raw : 0;
  });

  protected readonly wordCount = computed(() => {
    const t = this.draft().text.trim();
    return t ? t.split(/\s+/).length : 0;
  });

  ngOnDestroy(): void {
    this.stopRecording();
  }

  protected onTextInput(text: string): void {
    this.draftChange.emit({ ...this.draft(), text });
  }

  protected onConsentChange(consentGranted: boolean): void {
    this.draftChange.emit({ ...this.draft(), consentGranted });
  }

  protected async startRecording(): Promise<void> {
    this.micError.set(null);
    if (typeof navigator === 'undefined' || !navigator.mediaDevices?.getUserMedia) {
      this.micError.set('practice.micUnavailableFallback');
      return;
    }

    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const recorder = new MediaRecorder(stream);
      this.recordedChunks = [];
      recorder.ondataavailable = (ev) => {
        if (ev.data.size > 0) this.recordedChunks.push(ev.data);
      };
      recorder.onstop = () => {
        stream.getTracks().forEach((t) => t.stop());
        const mime = recorder.mimeType || 'audio/webm';
        const blob = new Blob(this.recordedChunks, { type: mime });
        const reader = new FileReader();
        reader.onloadend = () => {
          const base64 = typeof reader.result === 'string' ? reader.result : null;
          this.draftChange.emit({
            ...this.draft(),
            audioBase64: base64,
            audioContentType: mime.split(';')[0],
          });
        };
        reader.readAsDataURL(blob);
      };
      recorder.start();
      this.mediaRecorder = recorder;
      this.recording.set(true);
    } catch {
      this.micError.set('practice.micUnavailableFallback');
    }
  }

  protected stopRecording(): void {
    if (this.mediaRecorder && this.mediaRecorder.state !== 'inactive') {
      this.mediaRecorder.stop();
    }
    this.mediaRecorder = null;
    this.recording.set(false);
  }
}
