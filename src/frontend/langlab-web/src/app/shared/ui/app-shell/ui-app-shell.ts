import { Component, inject, input, signal } from '@angular/core';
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

  protected toggleDrawer(): void {
    this.drawerOpen.update((v) => !v);
  }

  protected closeDrawer(): void {
    this.drawerOpen.set(false);
  }

  protected logout(): void {
    this.closeDrawer();
    void this.sessionCoordinator.logout();
  }
}
