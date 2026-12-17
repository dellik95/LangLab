import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, output } from '@angular/core';
import type { AiMessageDto, TutorVocabItemDto } from '../../../core/ai/ai.models';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-ai-messages',
  imports: [DatePipe, TranslatePipe, UiIcon, UiSpeakButton],
  host: { class: 'contents' },
  templateUrl: './ai-messages.html',
})
export class AiMessages {
  readonly messages = input.required<readonly AiMessageDto[]>();
  readonly language = input.required<string>();
  readonly savedTerms = input<ReadonlySet<string>>(new Set());
  readonly reportedTraceIds = input<ReadonlySet<string>>(new Set());
  readonly tutorActions = input(false);
  readonly retry = output<AiMessageDto>();
  readonly save = output<TutorVocabItemDto>();
  readonly report = output<AiMessageDto>();
  protected readonly formatLocale = inject(I18nStore).intlLocale;
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly direction = computed(() => this.registry.findByCode(this.language()).writingDirection);
}
