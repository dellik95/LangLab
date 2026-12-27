import { Component, computed, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { SystemOperationsApiService } from '../../../core/admin/system-operations-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiCard, UiIcon } from '../../../shared/ui';
import { TranslationManagement } from '../ai/translation-management';
import { DEPENDENCY_HEALTH_TONES, dependencyStatusLabelKey } from '../health-tones';

@Component({
  selector: 'll-settings-integrations-tab',
  imports: [RouterLink, TranslatePipe, TranslationManagement, UiAlert, UiBadge, UiCard, UiIcon],
  template: `
    <div class="space-y-6">
      <!-- Live External Services Status Strip -->
      <ll-card>
        <div class="space-y-3">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <div class="space-y-0.5">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="cloud-check" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'admin.settingsIntegrationsServicesTitle' | t }}
              </h2>
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'admin.settingsIntegrationsServicesHint' | t }}
              </p>
            </div>
            <a
              routerLink="/admin/system"
              [queryParams]="{ tab: 'health' }"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline"
            >
              {{ 'admin.settingsOpenSystemOps' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
          </div>

          @if (healthResource.error()) {
            <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
          } @else if (health(); as h) {
            <div class="grid gap-2.5 sm:grid-cols-2 lg:grid-cols-3">
              @for (dep of h.dependencies; track dep.name) {
                <div
                  class="flex items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)]/60 px-3 py-2 text-xs"
                >
                  <div class="min-w-0">
                    <div class="font-bold text-[var(--color-text-primary)] truncate">{{ dep.name }}</div>
                    <div class="text-[11px] font-mono text-[var(--color-text-muted)]">
                      {{ dep.latencyMs }} {{ 'admin.msUnit' | t }}
                    </div>
                  </div>
                  <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                    {{ statusLabelKey(dep.status) | t }}
                  </ll-badge>
                </div>
              }
            </div>
          }
        </div>
      </ll-card>

      <!-- Translation Providers & Routing Configuration -->
      <div class="space-y-2">
        <div class="px-0.5">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="globe" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'admin.settingsIntegrationsTranslationTitle' | t }}
          </h2>
          <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">
            {{ 'admin.settingsIntegrationsTranslationHint' | t }}
          </p>
        </div>

        @defer (on immediate) {
          <ll-translation-management />
        } @loading {
          <p role="status" class="text-xs text-[var(--color-text-secondary)] py-4">
            {{ 'common.loading' | t }}
          </p>
        } @error {
          <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
        }
      </div>
    </div>
  `,
})
export class SettingsIntegrationsTab {
  private readonly systemOpsApi = inject(SystemOperationsApiService);

  protected readonly healthTones = DEPENDENCY_HEALTH_TONES;
  protected readonly healthResource = rxResource({
    stream: () => this.systemOpsApi.getSystemHealth(),
  });
  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );

  protected readonly statusLabelKey = dependencyStatusLabelKey;

  reload(): void {
    this.healthResource.reload();
  }
}
