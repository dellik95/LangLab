import { CdkTrapFocus } from '@angular/cdk/a11y';
import { afterRenderEffect, Component, ElementRef, inject, input, signal, viewChild } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionCoordinator } from '../../../core/session/session-coordinator.service';
import { SessionStore } from '../../../core/session/session.store';
import { BrandLogo } from '../brand-logo/brand-logo';
import { UiIcon } from '../icon/ui-icon';
import { UiLink } from '../link/ui-link';
import { LocaleSwitcher } from '../locale-switcher/locale-switcher';
import { ThemeSwitcher } from '../theme-switcher/theme-switcher';
import { UserAvatar } from '../user-avatar/user-avatar';

@Component({
  selector: 'll-app-shell',
  imports: [
    CdkTrapFocus,
    BrandLogo,
    LocaleSwitcher,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    ThemeSwitcher,
    TranslatePipe,
    UiIcon,
    UiLink,
    UserAvatar,
  ],
  templateUrl: './ui-app-shell.html',
  host: {
    '(window:resize)': 'onResize()',
    '(document:keydown.escape)': 'closeDrawer()',
  },
})
export class UiAppShell {
  protected readonly sessionStore = inject(SessionStore);
  private readonly sessionCoordinator = inject(SessionCoordinator);

  readonly brandLink = input<string | readonly unknown[]>('/app');
  readonly brandSubtitle = input<string | null>(null);
  readonly navAriaLabel = input.required<string>();
  readonly sidebarTone = input<'default' | 'admin'>('default');
  readonly profileSubtitle = input<string | null>(null);
  readonly backLinkTo = input<string | null>(null);
  readonly backLinkLabel = input<string | null>(null);
  readonly hasMobileBottomNav = input(false);

  protected readonly drawerOpen = signal(false);

  private readonly drawerToggle = viewChild.required<ElementRef<HTMLButtonElement>>('drawerToggle');
  private readonly drawerClose = viewChild.required<ElementRef<HTMLButtonElement>>('drawerClose');

  constructor() {
    afterRenderEffect(() => {
      if (this.drawerOpen()) this.drawerClose().nativeElement.focus();
    });
  }

  protected onResize(): void {
    if (this.drawerOpen() && !this.drawerToggle().nativeElement.getClientRects().length) {
      this.drawerOpen.set(false);
    }
  }

  protected closeDrawer(): void {
    if (!this.drawerOpen()) return;
    this.drawerOpen.set(false);
    this.drawerToggle().nativeElement.focus();
  }

  protected logout(): void {
    this.closeDrawer();
    void this.sessionCoordinator.logout();
  }
}
