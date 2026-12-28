import { Component, inject } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiCard, UiIcon, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-not-found-page',
  imports: [TranslatePipe, UiCard, UiIcon, UiLink],
  template: `
    <section class="min-h-[65vh] flex items-center justify-center px-4 py-12">
      <div class="w-full max-w-md">
        <ll-card padding="lg">
          <div class="text-center space-y-4 py-4">
            <span
              class="mx-auto inline-flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]"
              aria-hidden="true"
            >
              <ll-icon name="compass" [size]="28" />
            </span>
            <div class="space-y-1.5">
              <p class="text-xs font-extrabold uppercase tracking-widest text-[var(--color-primary-on-soft)]">
                404
              </p>
              <h1 class="text-2xl font-extrabold text-[var(--color-text-primary)]">
                {{ 'common.notFoundTitle' | t }}
              </h1>
              <p class="text-sm text-[var(--color-text-secondary)] leading-relaxed">
                {{ 'common.notFoundDesc' | t }}
              </p>
            </div>
            <div class="flex flex-wrap items-center justify-center gap-3 pt-2">
              <ll-link [to]="session.isAuthenticated() ? '/app' : '/'" variant="primary" size="md">
                <ll-icon name="home" [size]="15" />
                <span>{{ (session.isAuthenticated() ? 'nav.dashboard' : 'common.backHome') | t }}</span>
              </ll-link>
              <ll-link [to]="session.isAuthenticated() ? '/app/courses' : '/courses'" variant="secondary" size="md">
                <ll-icon name="book" [size]="15" />
                <span>{{ 'nav.courses' | t }}</span>
              </ll-link>
            </div>
          </div>
        </ll-card>
      </div>
    </section>
  `,
})
export class NotFoundPage {
  protected readonly session = inject(SessionStore);
}
