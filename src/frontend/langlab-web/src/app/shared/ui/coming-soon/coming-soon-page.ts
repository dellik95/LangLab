import { Component, computed, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiCard } from '../card/ui-card';
import { UiLink } from '../link/ui-link';

export interface PreviewFeatureItem {
  readonly icon: string;
  readonly titleKey: string;
  readonly descKey: string;
}

export interface ComingSoonRouteData {
  readonly titleKey: string;
  readonly subtitleKey: string;
  readonly icon: string;
  readonly ctaRoute: string;
  readonly ctaLabelKey: string;
  readonly previewItems?: readonly PreviewFeatureItem[];
}

@Component({
  selector: 'll-coming-soon-page',
  imports: [TranslatePipe, UiBadge, UiCard, UiLink],
  template: `
    <section class="space-y-6">
      <header class="flex flex-wrap items-center justify-between gap-4">
        <div class="flex items-center gap-3.5">
          <span
            class="inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-2xl"
            aria-hidden="true"
          >
            {{ data().icon }}
          </span>
          <div>
            <div class="flex flex-wrap items-center gap-2.5">
              <h1 class="text-2xl sm:text-3xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
                {{ data().titleKey | t }}
              </h1>
              <ll-badge tone="warm">{{ 'placeholder.comingSoonBadge' | t }}</ll-badge>
            </div>
            <p class="text-sm text-[var(--color-text-secondary)] mt-0.5">
              {{ data().subtitleKey | t }}
            </p>
          </div>
        </div>
      </header>

      <div class="rounded-3xl border border-[var(--color-border)] bg-gradient-to-br from-[var(--color-pastel-lavender)] via-[var(--color-surface-card)] to-[var(--color-pastel-warm)] p-6 sm:p-8 shadow-xs space-y-5">
        <div class="max-w-2xl space-y-2">
          <h2 class="text-lg font-bold text-[var(--color-text-primary)]">
            {{ 'placeholder.roadmapNoticeTitle' | t }}
          </h2>
          <p class="text-sm text-[var(--color-text-secondary)] leading-relaxed">
            {{ 'placeholder.roadmapNoticeBody' | t }}
          </p>
        </div>

        @if (data().previewItems?.length) {
          <div class="grid gap-4 sm:grid-cols-3 pt-1">
            @for (item of data().previewItems!; track item.titleKey) {
              <ll-card>
                <div class="space-y-2">
                  <span class="text-xl" aria-hidden="true">{{ item.icon }}</span>
                  <h3 class="text-sm font-bold text-[var(--color-text-primary)]">{{ item.titleKey | t }}</h3>
                  <p class="text-xs text-[var(--color-text-secondary)] leading-relaxed">{{ item.descKey | t }}</p>
                </div>
              </ll-card>
            }
          </div>
        }

        <div class="pt-2">
          <ll-link [to]="data().ctaRoute" variant="primary" size="md">
            <span>{{ data().ctaLabelKey | t }}</span>
            <span aria-hidden="true">→</span>
          </ll-link>
        </div>
      </div>
    </section>
  `,
})
export class ComingSoonPage {
  private readonly route = inject(ActivatedRoute);

  protected readonly data = computed<ComingSoonRouteData>(() => {
    const raw = this.route.snapshot.data as Partial<ComingSoonRouteData>;
    return {
      titleKey: raw.titleKey ?? 'nav.dashboard',
      subtitleKey: raw.subtitleKey ?? 'placeholder.roadmapNoticeBody',
      icon: raw.icon ?? '✨',
      ctaRoute: raw.ctaRoute ?? '/courses',
      ctaLabelKey: raw.ctaLabelKey ?? 'landing.secondaryCta',
      previewItems: raw.previewItems,
    };
  });
}
