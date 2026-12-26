import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, signal, DestroyRef } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiTextarea,
} from '../../../shared/ui';
import { AdminAiApiService, PlaygroundRunResultDto } from './admin-ai-api.service';
import { AgentEditor } from './agent-editor';

interface PlaygroundSamplePreset {
  readonly labelKey: string;
  readonly sample: string;
}

interface PlaygroundHistoryItem {
  readonly id: string;
  readonly ranAt: Date;
  readonly requestedModel: string;
  readonly temperature: number;
  readonly samplePreview: string;
  readonly result: PlaygroundRunResultDto;
}

const MAX_HISTORY_ITEMS = 6;

const AGENT_PRESETS: Readonly<Record<string, readonly PlaygroundSamplePreset[]>> = {
  translator: [
    { labelKey: 'admin.aiPresetGreeting', sample: 'Привіт! Як дістатися до центрального вокзалу?' },
    { labelKey: 'admin.aiPresetRestaurant', sample: 'Could we have the menu and two coffees, please?' },
  ],
  tutor: [
    { labelKey: 'admin.aiPresetGrammar', sample: 'Explain the difference between ser and estar with 2 simple examples.' },
    { labelKey: 'admin.aiPresetCorrection', sample: 'Ayer voy al restaurante con mis amigos y como tapas.' },
  ],
  roleplay: [
    { labelKey: 'admin.aiPresetCafe', sample: '¡Hola! Quiero un café con leche y un croissant, por favor.' },
    { labelKey: 'admin.aiPresetHotel', sample: 'Buenas tardes, tengo una reserva para dos noches.' },
  ],
  'writing-coach': [
    { labelKey: 'admin.aiPresetEssay', sample: 'Hola amigo, ayer voy a la playa y el tiempo esta muy bien.' },
    { labelKey: 'admin.aiPresetEmail', sample: 'Estimado señor, escribo para confirmar nuestra reunión de mañana.' },
  ],
  'exercise-generator': [
    { labelKey: 'admin.aiPresetDailyRoutine', sample: 'Daily routine and reflexive verbs (levantarse, ducharse, acostarse)' },
    { labelKey: 'admin.aiPresetTravel', sample: 'Ordering food and asking for directions at a train station' },
  ],
  'study-planner': [
    { labelKey: 'admin.aiPresetWeeklyPlan', sample: 'Goal: prepare for a 1-week trip, 20 minutes daily, focus on listening and speaking.' },
  ],
  'speaking-coach': [
    { labelKey: 'admin.aiPresetPronunciation', sample: 'Buenos días, quiero un café con leche por favor.' },
  ],
  'placement-assessor': [
    { labelKey: 'admin.aiPresetPlacement', sample: 'I can order food and talk about my past weekend, but subjunctive is still hard.' },
  ],
};

const FALLBACK_PRESETS: readonly PlaygroundSamplePreset[] = [
  { labelKey: 'admin.aiPresetGreeting', sample: 'Hello! Can you help me practice everyday phrases?' },
  { labelKey: 'admin.aiPresetGrammar', sample: 'Give a short explanation and two examples for this level.' },
];

@Component({
  selector: 'll-agent-playground',
  imports: [
    UiAlert,
    UiCard,
    UiIcon,
    UiBadge,
    UiField,
    UiSelect,
    UiInput,
    UiTextarea,
    UiButton,
    TranslatePipe,
    DatePipe,
    DecimalPipe,
  ],
  templateUrl: './agent-playground.html',
})
export class AgentPlayground {
  protected readonly editor = inject(AgentEditor);
  protected readonly selection = this.editor.selection;
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly api = inject(AdminAiApiService);
  private readonly languages = inject(LanguageRegistryStore);
  private readonly destroy = inject(DestroyRef);

  protected readonly runningPlayground = signal(false);
  protected readonly pgInstructionLocale = signal<string>(this.i18n.locale());
  protected readonly levelOptions = this.languages.levelOptions;
  protected readonly pgLevelCode = this.languages.levelSelection();
  protected readonly pgSampleInput = signal('');
  protected readonly prettyJson = signal(true);
  protected readonly copiedOutput = signal(false);
  protected readonly runHistory = signal<readonly PlaygroundHistoryItem[]>([]);
  protected readonly playgroundResult = linkedSignal({
    source: this.editor.draft,
    computation: (): PlaygroundRunResultDto | null => null,
  });

  protected readonly localeOptions = computed(() =>
    this.languages.instructionLocales().map((value) => ({
      value,
      label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
    })),
  );

  protected readonly languageOptions = this.languages.languageOptions;

  protected readonly samplePresets = computed<readonly PlaygroundSamplePreset[]>(() => {
    const key = this.selection.selectedAgentKey().toLowerCase();
    return AGENT_PRESETS[key] ?? FALLBACK_PRESETS;
  });

  protected readonly formattedOutput = computed(() => {
    const raw = this.playgroundResult()?.rawOutput ?? '';
    if (!this.prettyJson() || !raw.trim()) return raw;
    try {
      return JSON.stringify(JSON.parse(raw), null, 2);
    } catch {
      return raw;
    }
  });

  protected applyPreset(sample: string): void {
    this.pgSampleInput.set(sample);
  }

  protected selectHistoryEntry(entry: PlaygroundHistoryItem): void {
    this.playgroundResult.set(entry.result);
  }

  protected async copyOutput(): Promise<void> {
    const text = this.formattedOutput();
    if (!text || typeof navigator === 'undefined' || !navigator.clipboard) return;
    try {
      await navigator.clipboard.writeText(text);
      this.copiedOutput.set(true);
      setTimeout(() => {
        if (!this.destroy.destroyed) this.copiedOutput.set(false);
      }, 1800);
    } catch {
      // Ignore clipboard denials in restricted browser contexts.
    }
  }

  protected async executePlayground(): Promise<void> {
    const settings = this.editor.generationSettings();
    const draft = this.editor.draft();
    const sampleInput = this.pgSampleInput().trim();
    if (!settings || !draft || !sampleInput || this.runningPlayground()) return;
    const requestedModel = this.editor.effectiveDraftModel() || draft.base.model;
    const valid = () => !this.destroy.destroyed && this.editor.draft() === draft;
    this.runningPlayground.set(true);
    this.editor.feedbackMessage.set(null);
    try {
      const res = await firstValueFrom(
        this.api.runPlayground({
          agentKey: this.selection.selectedAgentKey(),
          versionId: draft.editingDraftId(),
          systemPromptTemplate: draft.draftTemplate() || null,
          languageOverridesJson: draft.draftLanguageOverrides() || null,
          model: requestedModel,
          provider: draft.draftProvider().trim() || null,
          ...settings,
          targetLanguage: this.editor.pgTargetLanguage(),
          targetVariant: null,
          instructionLocale: this.pgInstructionLocale(),
          levelCode: this.pgLevelCode(),
          sampleInput,
        }),
      );
      if (valid()) {
        this.playgroundResult.set(res);
        this.runHistory.update((items) => [
          {
            id: res.traceId,
            ranAt: new Date(),
            requestedModel,
            temperature: settings.temperature,
            samplePreview: sampleInput.length > 56 ? `${sampleInput.slice(0, 56)}…` : sampleInput,
            result: res,
          },
          ...items.slice(0, MAX_HISTORY_ITEMS - 1),
        ]);
      }
    } catch (err: unknown) {
      if (!valid()) return;
      this.editor.feedbackTone.set('error');
      this.editor.feedbackMessage.set(
        extractApiError(err, this.i18n.translate('common.errorGeneric')),
      );
    } finally {
      this.runningPlayground.set(false);
    }
  }
}
