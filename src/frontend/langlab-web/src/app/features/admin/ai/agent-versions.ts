import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../shared/ui';
import { AgentEditor } from './agent-editor';

@Component({
  selector: 'll-agent-versions',
  imports: [UiAlert, UiCard, UiIcon, UiBadge, UiButton, TranslatePipe, DatePipe, DecimalPipe],
  templateUrl: './agent-versions.html',
})
export class AgentVersions {
  protected readonly editor = inject(AgentEditor);
  protected readonly selection = this.editor.selection;
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected statusTone(status: string): 'success' | 'primary' | 'neutral' {
    if (status === 'Published') return 'success';
    if (status === 'Draft') return 'primary';
    return 'neutral';
  }
}
