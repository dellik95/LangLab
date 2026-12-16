import { Component, inject } from '@angular/core';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionProfile } from '../../../core/session/session-profile';

@Component({
  selector: 'll-locale-retry',
  imports: [TranslatePipe],
  template: `
    @if (i18n.loadFailure(); as locale) {
      <div role="alert" class="fixed bottom-4 left-4 z-50 rounded-xl bg-[var(--color-surface-card)] p-4 shadow-lg">
        <button type="button" (click)="profile.changeUiLocale(locale)">
          {{ 'common.retry' | t }} ({{ locale }})
        </button>
      </div>
    }
    @if (profile.failedLocale(); as locale) {
      <div role="alert" class="fixed bottom-4 left-1/2 z-50 -translate-x-1/2 rounded-xl bg-[var(--color-surface-card)] p-4 text-sm shadow-lg">
        {{ 'common.localeSaveFailed' | t }}
        <button type="button" class="ml-2 underline" (click)="profile.changeUiLocale(locale)">{{ 'common.retry' | t }}</button>
        <button type="button" class="ml-2 underline" (click)="profile.failedLocale.set(null)">{{ 'common.close' | t }}</button>
      </div>
    }
  `,
})
export class LocaleRetry {
  protected readonly i18n = inject(I18nStore);
  protected readonly profile = inject(SessionProfile);
}
