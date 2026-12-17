import { rxResource } from '@angular/core/rxjs-interop';
import { Component, computed, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { MistakesApiService } from '../../../core/practice/mistakes-api.service';
import { UiBadge, UiButton, UiCard, UiIcon, UiLink, UiStateBox } from '../../../shared/ui';

@Component({
  selector: 'll-dashboard-mistakes-card',
  host: { class: 'block' },
  imports: [TranslatePipe, UiBadge, UiButton, UiCard, UiIcon, UiLink, UiStateBox],
  template: `
    @if (queueResource.isLoading()) {
      <ll-state-box kind="loading" [title]="'common.loading' | t" />
    } @else if (queueResource.error()) {
      <ll-state-box kind="error" [title]="'common.errorGeneric' | t" [actionLabel]="'common.retry' | t" (action)="queueResource.reload()" />
    } @else if (queue(); as data) {
      @if (data.recommendMicroSession) {
        <ll-card padding="lg">
          <div class="flex flex-wrap items-center justify-between gap-4">
            <div class="flex items-start gap-4 min-w-0 flex-1">
              <span
                class="inline-flex h-12 w-12 shrink-0 items-center justify-center rounded-2xl bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-text)]"
                aria-hidden="true"
              >
                <ll-icon name="target" [size]="22" />
              </span>
              <div class="min-w-0 space-y-1">
                <div class="flex flex-wrap items-center gap-2">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                    {{ 'ux.mistakesCardTitle' | t }}
                  </h2>
                  <ll-badge tone="warm">
                    {{ data.activeCount }} {{ 'ux.mistakesCountUnit' | t }}
                  </ll-badge>
                </div>
                <p class="text-xs sm:text-sm text-[var(--color-text-secondary)] leading-relaxed">
                  {{ 'ux.mistakesCardDesc' | t : { count: data.activeCount } }}
                </p>
              </div>
            </div>

            <div class="flex flex-wrap items-center gap-3 shrink-0">
              @if (data.activePracticeCount > 0) {
                <ll-button
                  variant="primary"
                  size="sm"
                  [loading]="starting()"
                  (clicked)="startMicroSession()"
                >
                  <ll-icon name="bolt" [size]="15" />
                  <span>{{ 'ux.startMicroSessionCta' | t }}</span>
                </ll-button>
              }
              <ll-link to="/app/practice/mistakes" variant="secondary" size="sm">
                {{ 'ux.viewAllMistakesBtn' | t }}
              </ll-link>
            </div>
          </div>
        </ll-card>
      }
    }
  `,
})
export class DashboardMistakesCard {
  private readonly mistakesApi = inject(MistakesApiService);
  private readonly router = inject(Router);

  readonly targetLanguage = input('es');

  protected readonly starting = signal(false);

  protected readonly queueResource = rxResource({
    params: () => this.targetLanguage(),
    stream: ({ params }) => this.mistakesApi.getMistakes(params, 10),
  });

  protected readonly queue = computed(() => this.queueResource.hasValue() ? this.queueResource.value() : null);

  protected async startMicroSession(): Promise<void> {
    if (this.starting()) return;
    this.starting.set(true);
    try {
      const session = await firstValueFrom(
        this.mistakesApi.startMicroSession(this.targetLanguage(), 8),
      );
      await this.router.navigate(['/app/practice/session', session.sessionId]);
    } catch {
      await this.router.navigate(['/app/practice/mistakes']);
    } finally {
      this.starting.set(false);
    }
  }
}
