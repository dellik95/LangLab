import { TranslationManagement } from './translation-management';
import { Component, inject, viewChild } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiButton, UiIcon, UiPageHeader, UiTabs } from '../../../shared/ui';
import { AdminAiSelection } from './admin-ai-selection';
import { AgentEditor } from './agent-editor';
import { AgentVersions } from './agent-versions';
import { AgentPlayground } from './agent-playground';
import { AiReports } from './ai-reports';
import { AiLogs } from './ai-logs';
import { AiKnowledge } from './ai-knowledge';

@Component({
  selector: 'll-admin-ai-page',
  imports: [
    UiPageHeader,
    UiIcon,
    UiButton,
    UiTabs,
    UiAlert,
    AgentVersions,
    AgentPlayground,
    AiReports,
    AiLogs,
    AiKnowledge,
    TranslationManagement,
    TranslatePipe,
  ],
  providers: [AdminAiSelection, AgentEditor],
  templateUrl: './admin-ai-page.html',
})
export class AdminAiPage {
  protected readonly selection = inject(AdminAiSelection);
  private readonly logs = viewChild(AiLogs);
  private readonly reports = viewChild(AiReports);
  private readonly knowledge = viewChild(AiKnowledge);

  protected reloadAll() {
    if (this.selection.agentTab()) this.selection.reload();
    this.logs()?.reload();
    this.reports()?.reload();
    this.knowledge()?.reload();
  }
}
