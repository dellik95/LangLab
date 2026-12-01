import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { BrandLogo, LocaleSwitcher } from '../../shared/ui';

@Component({
  selector: 'll-public-shell',
  imports: [BrandLogo, LocaleSwitcher, RouterLink, RouterLinkActive, RouterOutlet, TranslatePipe],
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
