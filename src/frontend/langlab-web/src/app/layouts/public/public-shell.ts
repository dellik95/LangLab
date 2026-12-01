import { Component, signal } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LocaleSwitcher } from '../../shared/ui';

@Component({
  selector: 'll-public-shell',
  imports: [RouterLink, RouterOutlet, TranslatePipe, LocaleSwitcher],
  templateUrl: './public-shell.html',
  host: {
    '(document:keydown.escape)': 'closeMenu()',
  },
})
export class PublicShell {
  protected readonly mobileMenuOpen = signal(false);

  protected toggleMenu(): void {
    this.mobileMenuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.mobileMenuOpen.set(false);
  }
}
