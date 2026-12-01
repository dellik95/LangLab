import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionCoordinator } from '../../core/session/session-coordinator.service';
import { SessionStore } from '../../core/session/session.store';
import { BrandLogo, LocaleSwitcher, UserAvatar } from '../../shared/ui';

@Component({
  selector: 'll-student-shell',
  imports: [BrandLogo, LocaleSwitcher, RouterLink, RouterLinkActive, RouterOutlet, TranslatePipe, UserAvatar],
  templateUrl: './student-shell.html',
  host: {
    '(document:keydown.escape)': 'closeDrawer()',
  },
})
export class StudentShell {
  protected readonly sessionStore = inject(SessionStore);
  private readonly sessionCoordinator = inject(SessionCoordinator);
  protected readonly drawerOpen = signal(false);

  protected toggleDrawer(): void {
    this.drawerOpen.update((v) => !v);
  }

  protected closeDrawer(): void {
    this.drawerOpen.set(false);
  }

  protected logout(): void {
    void this.sessionCoordinator.logout();
  }
}
