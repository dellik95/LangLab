import { Component, inject, signal, viewChild } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiButton, UiIcon, UiPageHeader, UiTabs } from '../../../shared/ui';
import { SettingsAiTab } from '../settings/settings-ai-tab';
import type { SettingsFeedbackEvent } from '../settings/settings-config-tab';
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
    SettingsAiTab,
    AgentVersions,
    AgentPlayground,
    AiReports,
    AiLogs,
    AiKnowledge,
    TranslatePipe,
  ],
  providers: [AdminAiSelection, AgentEditor],
  templateUrl: './admin-ai-page.html',
})
export class AdminAiPage {
  protected readonly selection = inject(AdminAiSelection);
  private readonly models = viewChild(SettingsAiTab);
  private readonly logs = viewChild(AiLogs);
  private readonly reports = viewChild(AiReports);
  private readonly knowledge = viewChild(AiKnowledge);

  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected onFeedback(event: SettingsFeedbackEvent): void {
    this.feedbackTone.set(event.tone);
    this.feedback.set(event.message);
  }

  protected selectTab(tab: string): void {
    this.feedback.set(null);
    this.selection.open(tab);
  }

  protected reloadAll(): void {
    if (this.selection.agentTab()) this.selection.reload();
    this.models()?.reload();
    this.logs()?.reload();
    this.reports()?.reload();
    this.knowledge()?.reload();
  }
}
