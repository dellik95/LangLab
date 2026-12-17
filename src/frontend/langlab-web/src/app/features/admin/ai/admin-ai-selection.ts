import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { computed, inject, Injectable } from '@angular/core';
import { UiSelectOption, UiTabItem } from '../../../shared/ui';
import { AdminAiApiService } from './admin-ai-api.service';
import { ActivatedRoute, Router } from '@angular/router';

@Injectable()
export class AdminAiSelection {
  private readonly api = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);
  readonly tabs = computed<readonly UiTabItem[]>(() => [
    {
      id: 'translations',
      label: this.i18n.translate('controls.translations'),
      iconName: 'book-open',
    },
    { id: 'agents', label: this.i18n.translate('controls.agents'), iconName: 'cpu' },
    { id: 'playground', label: this.i18n.translate('controls.prompts'), iconName: 'sliders' },
    { id: 'knowledge', label: this.i18n.translate('controls.knowledge'), iconName: 'book-open' },
    { id: 'logs', label: this.i18n.translate('controls.logs'), iconName: 'bar-chart' },
    { id: 'reports', label: this.i18n.translate('controls.reports'), iconName: 'shield' },
  ]);

  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });
  readonly activeTab = computed(
    () => this.tabs().find((t) => t.id === this.params().get('tab'))?.id ?? 'agents',
  );
  readonly agentTab = computed(
    () => this.activeTab() === 'agents' || this.activeTab() === 'playground',
  );
  private readonly requiresAgents = computed(
    () => !['translations', 'knowledge'].includes(this.activeTab()),
  );
  readonly agentsResource = rxResource({
    params: () => (this.requiresAgents() ? true : undefined),
    stream: () => this.api.listAgents(),
  });
  readonly agents = computed(() =>
    this.agentsResource.hasValue() ? this.agentsResource.value() : [],
  );
  readonly selectedAgentKey = computed(
    () =>
      this.agents().find((a) => a.agentKey === this.params().get('agent'))?.agentKey ??
      this.agents()[0]?.agentKey ??
      '',
  );
  readonly agentDetailResource = rxResource({
    params: () => (this.agentTab() && this.selectedAgentKey()) || undefined,
    stream: ({ params }) => this.api.getAgentDetail(params),
  });
  readonly agentDetail = computed(() => {
    const row = this.agentDetailResource.hasValue() ? this.agentDetailResource.value() : null;
    return row?.agentKey === this.selectedAgentKey() ? row : null;
  });

  selectAgent(agent: string) {
    if (agent !== this.selectedAgentKey()) this.open(this.activeTab(), agent);
  }

  open(tab: string, agent = this.params().get('agent')) {
    if (this.tabs().some((item) => item.id === tab)) {
      void this.router.navigate([], {
        relativeTo: this.route,
        queryParamsHandling: 'merge',
        queryParams: { tab, agent },
      });
    }
  }

  reload() {
    this.agentsResource.reload();
    this.agentDetailResource.reload();
  }

  readonly agentSelectOptions = computed<readonly UiSelectOption[]>(() =>
    this.agents().map((a) => ({
      value: a.agentKey,
      label: a.agentKey,
      badge: `v${a.activeVersion}`,
    })),
  );

  readonly agentFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('notices.agents') },
    ...this.agents().map((a) => ({ value: a.agentKey, label: a.agentKey })),
  ]);
}
