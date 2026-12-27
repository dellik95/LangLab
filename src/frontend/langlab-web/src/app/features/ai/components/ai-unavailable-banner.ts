import { Component, computed, input } from '@angular/core';
import type { AiQuotaSummaryDto } from '../../../core/ai/ai.models';
import { isAiAgentUnavailable } from '../../../core/ai/ai-quota.helpers';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert } from '../../../shared/ui';

@Component({
  selector: 'll-ai-unavailable-banner',
  imports: [TranslatePipe, UiAlert],
  host: { class: 'contents' },
  template: `
    @if (isUnavailable()) {
      <ll-alert tone="warning" [message]="'ai.serviceTemporarilyUnavailable' | t" />
    }
  `,
})
export class AiUnavailableBanner {
  readonly quota = input.required<AiQuotaSummaryDto | null>();
  protected readonly isUnavailable = computed(() => isAiAgentUnavailable(this.quota()));
}
