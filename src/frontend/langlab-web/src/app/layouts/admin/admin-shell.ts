import { Component } from '@angular/core';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAppShell, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-admin-shell',
  imports: [TranslatePipe, UiAppShell, UiLink],
  templateUrl: './admin-shell.html',
})
export class AdminShell {}
