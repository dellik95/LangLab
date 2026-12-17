import { I18nStore } from '../../../core/i18n/i18n.store';
import { DecimalPipe } from '@angular/common';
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
  protected readonly runningPlayground = signal(false);
  protected readonly pgInstructionLocale = signal<string>(this.i18n.locale());
  protected readonly levelOptions = this.languages.levelOptions;
  protected readonly pgLevelCode = this.languages.levelSelection();
  protected readonly pgSampleInput = signal('');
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

  private readonly destroy = inject(DestroyRef);
  protected async executePlayground(): Promise<void> {
    const settings = this.editor.generationSettings();
    const draft = this.editor.draft();
    if (!settings || !draft || this.runningPlayground()) return;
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
          model: draft.draftModel(),
          ...settings,
          targetLanguage: this.editor.pgTargetLanguage(),
          targetVariant: null,
          instructionLocale: this.pgInstructionLocale(),
          levelCode: this.pgLevelCode(),
          sampleInput: this.pgSampleInput(),
        }),
      );
      if (valid()) this.playgroundResult.set(res);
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
