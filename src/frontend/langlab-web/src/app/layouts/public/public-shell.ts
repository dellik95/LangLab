import { CdkTrapFocus } from '@angular/cdk/a11y';
import { Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { BrandLogo, LocaleSwitcher, ThemeSwitcher } from '../../shared/ui/shell';
import { UiIcon, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-public-shell',
  imports: [CdkTrapFocus, BrandLogo, LocaleSwitcher, RouterOutlet, ThemeSwitcher, TranslatePipe, UiIcon, UiLink],
  templateUrl: './public-shell.html',
  host: {
    '(window:resize)': 'onResize()',
    '(document:keydown.escape)': 'closeMenu()',
  },
})
export class PublicShell {
  protected readonly session = inject(SessionStore);
  protected readonly mobileMenuOpen = signal(false);
  private readonly menuToggleBtn = viewChild<ElementRef<HTMLButtonElement>>('menuToggleBtn');

  protected onResize(): void {
    if (this.mobileMenuOpen() && !this.menuToggleBtn()?.nativeElement.getClientRects().length) {
      this.closeMenu();
    }
  }

  protected toggleMenu(): void {
    this.mobileMenuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.mobileMenuOpen.set(false);
  }
}
