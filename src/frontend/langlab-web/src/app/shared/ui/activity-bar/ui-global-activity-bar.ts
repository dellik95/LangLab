import { Component, inject } from '@angular/core';
import { HttpActivityStore } from '../../../core/api/http-activity.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';

@Component({
  selector: 'll-global-activity-bar',
  imports: [TranslatePipe],
  template: `
    @if (activity.showTopBar()) {
      <div
        class="fixed top-0 inset-x-0 z-[100] h-[3px] overflow-hidden bg-[var(--color-primary-soft)]/50 pointer-events-none"
        aria-hidden="true"
      >
        <div
          class="h-full w-1/3 rounded-full bg-gradient-to-r from-[var(--color-primary-start)] via-[var(--color-primary)] to-[var(--color-primary-end)] animate-ll-indeterminate"
        ></div>
      </div>
    }

    @if (activity.showStatusPill()) {
      <div
        role="status"
        aria-live="polite"
        class="fixed bottom-4 right-4 z-[90] pointer-events-none flex items-center gap-2.5 rounded-2xl border border-[var(--color-border-strong)] bg-[var(--color-surface-elevated)]/95 px-3.5 py-2 text-xs font-semibold text-[var(--color-text-primary)] shadow-[var(--shadow-elevated)] backdrop-blur-md"
      >
        <span
          class="inline-block h-3.5 w-3.5 shrink-0 rounded-full border-2 border-[var(--color-primary)]/30 border-t-[var(--color-primary)] animate-spin"
          aria-hidden="true"
        ></span>
        <span>{{ activity.statusLabelKey() | t }}</span>
        @if (activity.activeCount() > 1) {
          <span class="rounded-full bg-[var(--color-primary-soft)] px-1.5 py-0.5 text-[10px] font-bold text-[var(--color-primary-on-soft)]">
            {{ activity.activeCount() }}
          </span>
        }
      </div>
    }
  `,
})
export class UiGlobalActivityBar {
  protected readonly activity = inject(HttpActivityStore);
}
