import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { BrandLogo, LocaleSwitcher, ThemeSwitcher } from '../../shared/ui/shell';
import { UiIcon, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-public-shell',
  imports: [BrandLogo, LocaleSwitcher, RouterOutlet, ThemeSwitcher, TranslatePipe, UiIcon, UiLink],
  templateUrl: './public-shell.html',
  host: {
    '(document:keydown.escape)': 'onEscape()',
  },
})
export class PublicShell {
  protected readonly session = inject(SessionStore);
  protected readonly mobileMenuOpen = signal(false);
  private readonly menuToggleBtn = viewChild<ElementRef<HTMLButtonElement>>('menuToggleBtn');

  protected toggleMenu(): void {
    this.mobileMenuOpen.update((open) => !open);
  }

  protected onEscape(): void {
    if (this.mobileMenuOpen()) {
      this.mobileMenuOpen.set(false);
      this.menuToggleBtn()?.nativeElement.focus();
    }
  }

  protected closeMenu(): void {
    this.mobileMenuOpen.set(false);
  }
}
