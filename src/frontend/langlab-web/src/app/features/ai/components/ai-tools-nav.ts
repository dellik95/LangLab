import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon, UiIconName } from '../../../shared/ui';

interface AiNavLink {
  readonly route: string;
  readonly labelKey: string;
  readonly icon: UiIconName;
}

@Component({
  selector: 'll-ai-tools-nav',
  imports: [RouterLink, RouterLinkActive, TranslatePipe, UiIcon],
  template: `
    <nav
      class="flex flex-wrap items-center gap-2 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-1.5"
      [attr.aria-label]="'ai.toolsNavLabel' | t"
    >
      @for (item of items; track item.route) {
        <a
          [routerLink]="item.route"
          routerLinkActive="bg-[var(--color-primary)] text-white shadow-xs"
          [routerLinkActiveOptions]="{ exact: true }"
          class="inline-flex items-center gap-2 rounded-xl px-3.5 py-2 text-sm font-semibold text-[var(--color-text-secondary)] hover:text-[var(--color-text-primary)] hover:bg-[var(--color-surface-subtle)] transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-primary)]"
        >
          <ll-icon [name]="item.icon" [size]="16" />
          <span>{{ item.labelKey | t }}</span>
        </a>
      }
    </nav>
  `,
})
export class AiToolsNav {
  protected readonly items: readonly AiNavLink[] = [
    { route: '/app/ai-tutor', labelKey: 'ai.navTutor', icon: 'message' },
    { route: '/app/ai/translator', labelKey: 'ai.navTranslator', icon: 'sparkles' },
    { route: '/app/ai/generator', labelKey: 'ai.navGenerator', icon: 'bolt' },
  ];
}
