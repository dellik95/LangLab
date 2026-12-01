import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAppShell, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-student-shell',
  imports: [RouterLink, TranslatePipe, UiAppShell, UiLink],
  templateUrl: './student-shell.html',
})
export class StudentShell {}
