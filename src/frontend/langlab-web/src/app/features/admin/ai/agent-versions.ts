import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiInput,
  UiSelect,
  type UiSelectOption,
  UiStatCard,
} from '../../../shared/ui';
import type { AdminAgentVersionDto } from './admin-ai-api.service';
import { AgentEditor } from './agent-editor';

export interface PromptDiffLine {
  readonly kind: 'same' | 'added' | 'removed';
  readonly text: string;
}

export function computeLineDiff(beforeText: string, afterText: string): readonly PromptDiffLine[] {
  const a = beforeText.replace(/\r\n/g, '\n').split('\n');
  const b = afterText.replace(/\r\n/g, '\n').split('\n');
  const m = a.length;
  const n = b.length;

  // Guard against huge templates by falling back to simple prefix/suffix comparison.
  if (m * n > 250_000) {
    return [
      ...a.map((text): PromptDiffLine => ({ kind: 'removed', text })),
      ...b.map((text): PromptDiffLine => ({ kind: 'added', text })),
    ];
  }

  const dp: number[][] = Array.from({ length: m + 1 }, () => new Array<number>(n + 1).fill(0));
  for (let i = m - 1; i >= 0; i--) {
    for (let j = n - 1; j >= 0; j--) {
      dp[i][j] = a[i] === b[j] ? dp[i + 1][j + 1] + 1 : Math.max(dp[i + 1][j], dp[i][j + 1]);
    }
  }

  const result: PromptDiffLine[] = [];
  let i = 0;
  let j = 0;
  while (i < m && j < n) {
    if (a[i] === b[j]) {
      result.push({ kind: 'same', text: a[i] });
      i++;
      j++;
    } else if (dp[i + 1][j] >= dp[i][j + 1]) {
      result.push({ kind: 'removed', text: a[i] });
      i++;
    } else {
      result.push({ kind: 'added', text: b[j] });
      j++;
    }
  }
  while (i < m) {
    result.push({ kind: 'removed', text: a[i++] });
  }
  while (j < n) {
    result.push({ kind: 'added', text: b[j++] });
  }
  return result;
}

@Component({
  selector: 'll-agent-versions',
  imports: [
    DatePipe,
    DecimalPipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiInput,
    UiSelect,
    UiStatCard,
  ],
  templateUrl: './agent-versions.html',
})
export class AgentVersions {
  protected readonly editor = inject(AgentEditor);
  protected readonly selection = this.editor.selection;
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;

  protected readonly agentSearch = signal('');
  protected readonly statusFilter = signal<'all' | 'enabled' | 'disabled'>('all');
  protected readonly showDiff = signal(false);

  protected readonly enabledCount = computed(
    () => this.selection.agents().filter((a) => a.isEnabled).length,
  );
  protected readonly totalVersionsCount = computed(() =>
    this.selection.agents().reduce((acc, a) => acc + a.totalVersions, 0),
  );
  protected readonly draftsPendingCount = computed(
    () => this.selection.agents().filter((a) => a.latestDraftVersionId !== null).length,
  );

  protected readonly filteredAgents = computed(() => {
    const query = this.agentSearch().trim().toLowerCase();
    const filter = this.statusFilter();
    return this.selection.agents().filter((agent) => {
      if (filter === 'enabled' && !agent.isEnabled) return false;
      if (filter === 'disabled' && agent.isEnabled) return false;
      if (!query) return true;
      return (
        agent.agentKey.toLowerCase().includes(query) ||
        agent.model.toLowerCase().includes(query) ||
        agent.provider.toLowerCase().includes(query)
      );
    });
  });

  protected readonly versionSelectOptions = computed<readonly UiSelectOption[]>(() =>
    (this.selection.agentDetail()?.versions ?? []).map((v) => ({
      value: v.id,
      label: `v${v.version} · ${v.promptVersion}`,
      badge: v.isActive ? 'Active' : v.status,
    })),
  );

  protected readonly diffBaseId = linkedSignal<readonly AdminAgentVersionDto[], string>({
    source: () => this.selection.agentDetail()?.versions ?? [],
    computation: (versions) => {
      if (versions.length < 2) return versions[0]?.id ?? '';
      const active = versions.find((v) => v.isActive);
      return active?.id ?? versions[1].id;
    },
  });

  protected readonly diffTargetId = linkedSignal<readonly AdminAgentVersionDto[], string>({
    source: () => this.selection.agentDetail()?.versions ?? [],
    computation: (versions) => {
      if (versions.length < 2) return versions[0]?.id ?? '';
      const draft = versions.find((v) => v.status === 'Draft');
      if (draft) return draft.id;
      const active = versions.find((v) => v.isActive);
      return versions.find((v) => v.id !== active?.id)?.id ?? versions[0].id;
    },
  });

  protected readonly diffBaseVersion = computed(() =>
    this.selection.agentDetail()?.versions.find((v) => v.id === this.diffBaseId()) ?? null,
  );
  protected readonly diffTargetVersion = computed(() =>
    this.selection.agentDetail()?.versions.find((v) => v.id === this.diffTargetId()) ?? null,
  );

  protected readonly diffLines = computed<readonly PromptDiffLine[]>(() => {
    const base = this.diffBaseVersion();
    const target = this.diffTargetVersion();
    if (!base || !target) return [];
    return computeLineDiff(base.systemPromptTemplate, target.systemPromptTemplate);
  });

  protected readonly diffStats = computed(() => {
    let added = 0;
    let removed = 0;
    for (const line of this.diffLines()) {
      if (line.kind === 'added') added++;
      else if (line.kind === 'removed') removed++;
    }
    return { added, removed };
  });

  protected statusTone(status: string): 'success' | 'primary' | 'neutral' {
    if (status === 'Published') return 'success';
    if (status === 'Draft') return 'primary';
    return 'neutral';
  }
}
