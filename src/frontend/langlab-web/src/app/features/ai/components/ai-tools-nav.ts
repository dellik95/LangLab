import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, EntitlementKey, SessionStore } from '../../../core/session/session.store';
import { UiIcon, UiIconName } from '../../../shared/ui';

interface AiNavLink {
  readonly route: string;
  readonly labelKey: string;
  readonly icon: UiIconName;
  readonly entitlementKey?: EntitlementKey;
}

const ALL_AI_TOOLS: readonly AiNavLink[] = [
  {
    route: '/app/ai-tutor',
    labelKey: 'ai.navTutor',
    icon: 'message',
  },
  {
    route: '/app/ai/roleplay',
    labelKey: 'ai.navRoleplay',
    icon: 'users',
    entitlementKey: ENTITLEMENT_KEYS.aiRoleplay,
  },
  {
    route: '/app/ai/translator',
    labelKey: 'ai.navTranslator',
    icon: 'sparkles',
  },
  {
    route: '/app/ai/generator',
    labelKey: 'ai.navGenerator',
    icon: 'bolt',
    entitlementKey: ENTITLEMENT_KEYS.aiExerciseGenerator,
  },
  {
    route: '/app/ai/writing',
    labelKey: 'ai.navWriting',
    icon: 'edit',
    entitlementKey: ENTITLEMENT_KEYS.aiWritingReview,
  },
  {
    route: '/app/ai/speaking',
    labelKey: 'ai.navSpeaking',
    icon: 'flame',
    entitlementKey: ENTITLEMENT_KEYS.aiPronunciation,
  },
  {
    route: '/app/ai/study-plan',
    labelKey: 'ai.navStudyPlan',
    icon: 'target',
    entitlementKey: ENTITLEMENT_KEYS.aiTutor,
  },
];

@Component({
  selector: 'll-ai-tools-nav',
  imports: [RouterLink, RouterLinkActive, TranslatePipe, UiIcon],
  template: `
    <aside class="rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-4 shadow-xs space-y-4">
      <div class="space-y-1.5">
        <h2 class="px-2.5 text-xs font-bold uppercase tracking-wider text-[var(--color-text-secondary)]">
          {{ 'ai.toolsNavLabel' | t }}
        </h2>

        <nav class="flex flex-row lg:flex-col flex-wrap gap-1" [attr.aria-label]="'ai.toolsNavLabel' | t">
          @for (item of visibleItems(); track item.route) {
            <a
              [routerLink]="item.route"
              routerLinkActive="bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)] font-semibold"
              [routerLinkActiveOptions]="{ exact: true }"
              class="inline-flex items-center gap-2.5 rounded-xl px-3 py-2.5 text-sm font-medium text-[var(--color-text-secondary)] hover:text-[var(--color-text-primary)] hover:bg-[var(--color-surface-subtle)] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-primary)]"
            >
              <ll-icon [name]="item.icon" [size]="17" />
              <span class="truncate">{{ (item.route === '/app/ai-tutor' && !sessionStore.hasEntitlement('ai.tutor') ? 'm4.lessonSearch' : item.labelKey) | t }}</span>
            </a>
          }
        </nav>
      </div>

      <ng-content />
    </aside>
  `,
})
export class AiToolsNav {
  protected readonly sessionStore = inject(SessionStore);

  protected readonly visibleItems = computed<readonly AiNavLink[]>(() => {
    if (!this.sessionStore.isAuthenticated()) {
      return ALL_AI_TOOLS;
    }

    return ALL_AI_TOOLS.filter((item) => !item.entitlementKey || this.sessionStore.hasEntitlement(item.entitlementKey));
  });
}
