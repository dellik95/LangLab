import { Component, computed, inject } from '@angular/core';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { ThemeService } from '../../../core/theme/theme.service';

@Component({
  selector: 'll-theme-switcher',
  template: `
    <button
      type="button"
      (click)="themeService.toggleLightDark()"
      [attr.aria-label]="ariaLabel()"
      [title]="ariaLabel()"
      class="inline-flex h-9 w-9 items-center justify-center rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-secondary)] hover:bg-[var(--color-primary-soft)] hover:text-[var(--color-primary)] transition-colors cursor-pointer"
    >
      @if (themeService.resolvedTheme() === 'dark') {
        <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
          <circle cx="12" cy="12" r="5" />
          <line x1="12" y1="1" x2="12" y2="3" />
          <line x1="12" y1="21" x2="12" y2="23" />
          <line x1="4.22" y1="4.22" x2="5.64" y2="5.64" />
          <line x1="18.36" y1="18.36" x2="19.78" y2="19.78" />
          <line x1="1" y1="12" x2="3" y2="12" />
          <line x1="21" y1="12" x2="23" y2="12" />
          <line x1="4.22" y1="19.78" x2="5.64" y2="18.36" />
          <line x1="18.36" y1="5.64" x2="19.78" y2="4.22" />
        </svg>
      } @else {
        <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
          <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
        </svg>
      }
    </button>
  `,
})
export class ThemeSwitcher {
  protected readonly themeService = inject(ThemeService);
  private readonly i18n = inject(I18nStore);

  protected readonly ariaLabel = computed(() =>
    this.themeService.resolvedTheme() === 'dark'
      ? this.i18n.translate('profile.themeLight')
      : this.i18n.translate('profile.themeDark'),
  );
}
