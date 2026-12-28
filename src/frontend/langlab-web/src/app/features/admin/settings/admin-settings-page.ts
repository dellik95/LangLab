import { Component, computed, effect, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiIcon,
  UiPageHeader,
  type UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import { SettingsBillingTab } from './settings-billing-tab';
import { SettingsConfigTab, type SettingsFeedbackEvent } from './settings-config-tab';
import { SettingsIntegrationsTab } from './settings-integrations-tab';
import { SettingsSecurityTab } from './settings-security-tab';

const VALID_TABS = new Set(['general', 'integrations', 'billing', 'security']);
const TAB_ALIASES: Readonly<Record<string, string>> = {
  config: 'general',
  translations: 'integrations',
};

@Component({
  selector: 'll-admin-settings-page',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiIcon,
    UiPageHeader,
    UiTabs,
    SettingsConfigTab,
    SettingsIntegrationsTab,
    SettingsBillingTab,
    SettingsSecurityTab,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'nav.adminSettings' | t"
        [subtitle]="'admin.settingsHubSubtitle' | t"
      >
        <ll-icon headerIcon name="settings" [size]="22" />
        <ll-button headerActions variant="secondary" size="sm" (clicked)="reloadActiveTab()">
          <ll-icon name="refresh" [size]="15" />
          {{ 'common.refresh' | t }}
        </ll-button>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs
        [ariaLabel]="'nav.adminSettings' | t"
        [items]="tabs()"
        [activeId]="activeTab()"
        (activeIdChange)="selectTab($event)"
      >
        @if (!isRedirectingLegacyAiTab()) {
          @switch (activeTab()) {
            @case ('general') {
              <ll-settings-config-tab (feedback)="onFeedback($event)" />
            }
            @case ('integrations') {
              <ll-settings-integrations-tab />
            }
            @case ('billing') {
              <ll-settings-billing-tab (feedback)="onFeedback($event)" />
            }
            @case ('security') {
              <ll-settings-security-tab (feedback)="onFeedback($event)" />
            }
          }
        }
      </ll-tabs>
    </section>
  `,
})
export class AdminSettingsPage {
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly configTab = viewChild(SettingsConfigTab);
  private readonly integrationsTab = viewChild(SettingsIntegrationsTab);
  private readonly billingTab = viewChild(SettingsBillingTab);
  private readonly securityTab = viewChild(SettingsSecurityTab);

  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly isRedirectingLegacyAiTab = computed(() => this.params().get('tab') === 'ai');

  constructor() {
    // Seamless redirect for legacy deep links from /admin/settings?tab=ai into the unified AI Platform hub
    effect(() => {
      if (this.isRedirectingLegacyAiTab()) {
        void this.router.navigate(['/admin/ai'], {
          queryParams: { tab: 'models' },
          replaceUrl: true,
        });
      }
    });
  }

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    const normalized = raw ? (TAB_ALIASES[raw] ?? raw) : 'general';
    return VALID_TABS.has(normalized) ? normalized : 'general';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'general', label: this.i18n.translate('admin.settingsTabConfig'), iconName: 'sliders' },
    {
      id: 'integrations',
      label: this.i18n.translate('admin.settingsTabIntegrations'),
      iconName: 'globe',
    },
    {
      id: 'billing',
      label: this.i18n.translate('admin.settingsTabBilling'),
      iconName: 'credit-card',
    },
    {
      id: 'security',
      label: this.i18n.translate('admin.settingsTabSecurity'),
      iconName: 'shield',
    },
  ]);

  protected selectTab(tab: string): void {
    const normalized = TAB_ALIASES[tab] ?? tab;
    if (!VALID_TABS.has(normalized)) return;
    this.feedback.set(null);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParamsHandling: 'merge',
      queryParams: { tab: normalized === 'general' ? null : normalized },
    });
  }

  protected onFeedback(event: SettingsFeedbackEvent): void {
    this.feedbackTone.set(event.tone);
    this.feedback.set(event.message);
  }

  protected reloadActiveTab(): void {
    this.configTab()?.reload();
    this.integrationsTab()?.reload();
    this.billingTab()?.reload();
    this.securityTab()?.reload();
  }
}
