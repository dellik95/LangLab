import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiCard, UiIcon, UiStateBox } from '../../../shared/ui';
import {
  DEPENDENCY_HEALTH_TONES,
  dependencyStatusLabelKey,
  dependencyStatusTone,
} from '../health-tones';

@Component({
  selector: 'll-system-health-tab',
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiCard, UiIcon, UiStateBox],
  template: `
    @if (healthResource.isLoading() && !health()) {
      <ll-state-box kind="loading" [title]="'common.loading' | t" />
    } @else if (healthResource.error()) {
      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
    } @else if (health(); as h) {
      <div class="space-y-4">
        <ll-card>
          <div class="flex flex-wrap items-center justify-between gap-3 text-xs">
            <div class="flex items-center gap-2.5">
              <ll-icon name="activity" [size]="17" class="text-[var(--color-primary)]" />
              <span class="font-extrabold text-sm text-[var(--color-text-primary)]">
                {{ 'admin.systemOverallStatusLabel' | t }}
              </span>
              <ll-badge [tone]="statusTone(h.overallStatus)" [dot]="true">
                {{ statusLabelKey(h.overallStatus) | t }}
              </ll-badge>
            </div>
            <span class="text-[var(--color-text-muted)]">
              {{ 'admin.systemCheckedAt' | t }}:
              {{ h.checkedAtUtc | date: 'medium' : undefined : formatLocale() }}
            </span>
          </div>
        </ll-card>

        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          @for (dep of h.dependencies; track dep.name) {
            <ll-card>
              <div class="space-y-2.5">
                <div class="flex items-center justify-between gap-2">
                  <span class="font-extrabold text-sm text-[var(--color-text-primary)]">
                    {{ dep.name }}
                  </span>
                  <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                    {{ statusLabelKey(dep.status) | t }}
                  </ll-badge>
                </div>
                <p class="text-xs text-[var(--color-text-secondary)]">{{ dep.detail }}</p>
                <div class="text-[11px] font-mono text-[var(--color-text-muted)]">
                  {{ dep.latencyMs }} {{ 'admin.msUnit' | t }}
                </div>
              </div>
            </ll-card>
          }
        </div>
      </div>
    }
  `,
})
export class SystemHealthTab {
  private readonly i18n = inject(I18nStore);
  private readonly api = inject(SystemOperationsApiService);

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly healthTones = DEPENDENCY_HEALTH_TONES;
  protected readonly healthResource = rxResource({
    stream: () => this.api.getSystemHealth(),
  });
  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );

  protected readonly statusTone = dependencyStatusTone;
  protected readonly statusLabelKey = dependencyStatusLabelKey;

  reload(): void {
    this.healthResource.reload();
  }
}
