import { Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { BrandLogo, LocaleSwitcher, ThemeSwitcher, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-public-shell',
  imports: [BrandLogo, LocaleSwitcher, RouterOutlet, ThemeSwitcher, TranslatePipe, UiLink],
  templateUrl: './public-shell.html',
  host: {
    '(document:keydown.escape)': 'closeMenu()',
  },
})
export class PublicShell {
  protected readonly session = inject(SessionStore);
  protected readonly mobileMenuOpen = signal(false);

  protected toggleMenu(): void {
    this.mobileMenuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.mobileMenuOpen.set(false);
  }
}
