import { Component, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { LocaleSwitcher } from '../../shared/ui';

@Component({
  selector: 'll-admin-shell',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, TranslatePipe, LocaleSwitcher],
  templateUrl: './admin-shell.html',
  host: {
    '(document:keydown.escape)': 'closeDrawer()',
  },
})
export class AdminShell {
  protected readonly drawerOpen = signal(false);

  protected toggleDrawer(): void {
    this.drawerOpen.update((v) => !v);
  }

  protected closeDrawer(): void {
    this.drawerOpen.set(false);
  }
}
