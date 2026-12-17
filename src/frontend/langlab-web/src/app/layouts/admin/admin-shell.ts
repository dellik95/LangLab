import { Component, inject, ViewEncapsulation } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiAppShell } from '../../shared/ui/shell';
import { UiIcon, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-admin-shell',
  styleUrl: './admin-tables.css',
  encapsulation: ViewEncapsulation.None,
  imports: [TranslatePipe, UiAppShell, UiIcon, UiLink],
  templateUrl: './admin-shell.html',
})
export class AdminShell {
  protected readonly sessionStore = inject(SessionStore);
}
