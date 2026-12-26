import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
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
import { SettingsAiTab } from './settings-ai-tab';
import { SettingsBillingTab } from './settings-billing-tab';
import { SettingsConfigTab, type SettingsFeedbackEvent } from './settings-config-tab';

const VALID_TABS = new Set(['config', 'ai', 'billing']);

@Component({
  selector: 'll-admin-settings-page',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiButton,
    UiIcon,
    UiPageHeader,
    UiTabs,
    SettingsConfigTab,
    SettingsAiTab,
    SettingsBillingTab,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'nav.adminSettings' | t"
        [subtitle]="'admin.settingsHubSubtitle' | t"
      >
        <ll-icon headerIcon name="settings" [size]="22" />
        <div headerActions class="flex items-center gap-2">
          <a
            routerLink="/admin/ai"
            [queryParams]="{ tab: 'playground' }"
            class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-1.5 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] transition-colors"
          >
            <ll-icon name="terminal" [size]="14" />
            {{ 'admin.aiPlaygroundTitle' | t }}
          </a>
          <ll-button variant="secondary" size="sm" (clicked)="reloadActiveTab()">
            <ll-icon name="refresh" [size]="15" />
            {{ 'common.refresh' | t }}
          </ll-button>
        </div>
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
        @switch (activeTab()) {
          @case ('config') {
            <ll-settings-config-tab (feedback)="onFeedback($event)" />
          }
          @case ('ai') {
            <ll-settings-ai-tab (feedback)="onFeedback($event)" />
          }
          @case ('billing') {
            <ll-settings-billing-tab (feedback)="onFeedback($event)" />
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
  private readonly aiTab = viewChild(SettingsAiTab);
  private readonly billingTab = viewChild(SettingsBillingTab);

  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'config';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'config', label: this.i18n.translate('admin.settingsTabConfig'), iconName: 'sliders' },
    { id: 'ai', label: this.i18n.translate('admin.settingsTabAi'), iconName: 'cpu' },
    {
      id: 'billing',
      label: this.i18n.translate('admin.settingsTabBilling'),
      iconName: 'credit-card',
    },
  ]);

  protected selectTab(tab: string): void {
    if (!VALID_TABS.has(tab)) return;
    this.feedback.set(null);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParamsHandling: 'merge',
      queryParams: { tab },
    });
  }

  protected onFeedback(event: SettingsFeedbackEvent): void {
    this.feedbackTone.set(event.tone);
    this.feedback.set(event.message);
  }

  protected reloadActiveTab(): void {
    this.configTab()?.reload();
    this.aiTab()?.reload();
    this.billingTab()?.reload();
  }
}
