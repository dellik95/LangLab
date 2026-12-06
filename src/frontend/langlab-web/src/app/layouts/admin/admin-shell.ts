import { Component, inject } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiAppShell, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-admin-shell',
  imports: [TranslatePipe, UiAppShell, UiLink],
  templateUrl: './admin-shell.html',
})
export class AdminShell {
  protected readonly sessionStore = inject(SessionStore);
}
