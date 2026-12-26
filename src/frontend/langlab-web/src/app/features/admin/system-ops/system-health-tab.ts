import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiCard } from '../../../shared/ui';
import { DEPENDENCY_HEALTH_TONES } from '../health-tones';

@Component({
  selector: 'll-system-health-tab',
  imports: [TranslatePipe, UiAlert, UiBadge, UiCard],
  template: `
    @if (healthResource.error()) {
      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
    } @else if (health(); as h) {
      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        @for (dep of h.dependencies; track dep.name) {
          <ll-card>
            <div class="space-y-2.5">
              <div class="flex items-center justify-between gap-2">
                <span class="font-extrabold text-sm text-[var(--color-text-primary)]">
                  {{ dep.name }}
                </span>
                <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                  {{ dep.status }}
                </ll-badge>
              </div>
              <p class="text-xs text-[var(--color-text-secondary)]">{{ dep.detail }}</p>
              <div class="text-[11px] font-mono text-[var(--color-text-muted)]">
                {{ dep.latencyMs }} ms
              </div>
            </div>
          </ll-card>
        }
      </div>
    }
  `,
})
export class SystemHealthTab {
  private readonly api = inject(SystemOperationsApiService);

  protected readonly healthTones = DEPENDENCY_HEALTH_TONES;
  protected readonly healthResource = rxResource({
    stream: () => this.api.getSystemHealth(),
  });
  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );

  reload(): void {
    this.healthResource.reload();
  }
}
