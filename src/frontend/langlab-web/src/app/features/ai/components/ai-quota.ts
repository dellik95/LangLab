import { Component, computed, inject, input } from '@angular/core';
import type { AiQuotaSummaryDto } from '../../../core/ai/ai.models';
import { isTokenQuotaExhausted } from '../../../core/ai/ai-quota.helpers';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-ai-quota',
  imports: [TranslatePipe, UiIcon],
  host: { class: 'contents' },
  templateUrl: './ai-quota.html',
})
export class AiQuota {
  readonly quota = input.required<AiQuotaSummaryDto | null>();
  protected readonly formatLocale = inject(I18nStore).intlLocale;
  protected readonly compactRemainingTokens = computed(() =>
    new Intl.NumberFormat(this.formatLocale(), { notation: 'compact' }).format(this.quota()?.remainingTokens ?? 0));
  protected readonly isExhausted = computed(() => isTokenQuotaExhausted(this.quota()));
}
