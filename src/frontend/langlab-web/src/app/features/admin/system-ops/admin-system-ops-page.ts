import { Component, computed, effect, inject, signal, viewChild } from '@angular/core';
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
import { SystemAuditTab } from './system-audit-tab';
import { SystemHealthTab } from './system-health-tab';
import { type SystemOpsFeedbackEvent, SystemJobsTab } from './system-jobs-tab';
import { SystemStorageTab } from './system-storage-tab';

const VALID_TABS = new Set(['health', 'jobs', 'audit', 'storage']);

@Component({
  selector: 'll-admin-system-ops-page',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiButton,
    UiIcon,
    UiPageHeader,
    UiTabs,
    SystemHealthTab,
    SystemJobsTab,
    SystemAuditTab,
    SystemStorageTab,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'m4.systemOpsTitle' | t"
        [subtitle]="'m4.systemOpsSubtitle' | t"
      >
        <ll-icon headerIcon name="activity" [size]="22" />
        <div headerActions class="flex flex-wrap items-center gap-2">
          <a
            routerLink="/admin/settings"
            class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-1.5 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] transition-colors"
          >
            <ll-icon name="settings" [size]="14" />
            {{ 'nav.adminSettings' | t }}
          </a>
          <ll-button variant="secondary" size="sm" (clicked)="reloadActiveTab()">
            <ll-icon name="refresh" [size]="14" />
            {{ 'common.refresh' | t }}
          </ll-button>
        </div>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs
        [ariaLabel]="'nav.adminSystemOps' | t"
        [items]="tabs()"
        [activeId]="activeTab()"
        (activeIdChange)="selectTab($event)"
      >
        @switch (activeTab()) {
          @case ('health') {
            <ll-system-health-tab />
          }
          @case ('jobs') {
            <ll-system-jobs-tab (feedback)="onFeedback($event)" />
          }
          @case ('audit') {
            <ll-system-audit-tab />
          }
          @case ('storage') {
            <ll-system-storage-tab />
          }
        }
      </ll-tabs>
    </section>
  `,
})
export class AdminSystemOpsPage {
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly healthTab = viewChild(SystemHealthTab);
  private readonly jobsTab = viewChild(SystemJobsTab);
  private readonly auditTab = viewChild(SystemAuditTab);
  private readonly storageTab = viewChild(SystemStorageTab);

  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  constructor() {
    // Seamless redirect for legacy deep links from /admin/system?tab=config to centralized Settings Hub
    effect(() => {
      if (this.params().get('tab') === 'config') {
        void this.router.navigate(['/admin/settings'], {
          queryParams: { tab: 'general' },
          replaceUrl: true,
        });
      }
    });
  }

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'health';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'health', label: this.i18n.translate('controls.deps'), iconName: 'activity' },
    { id: 'jobs', label: this.i18n.translate('controls.jobs'), iconName: 'cpu' },
    { id: 'audit', label: this.i18n.translate('controls.traces'), iconName: 'shield' },
    { id: 'storage', label: this.i18n.translate('controls.storage'), iconName: 'folder' },
  ]);

  protected selectTab(tab: string): void {
    if (!VALID_TABS.has(tab)) return;
    this.feedback.set(null);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParamsHandling: 'merge',
      queryParams: { tab: tab === 'health' ? null : tab },
    });
  }

  protected onFeedback(event: SystemOpsFeedbackEvent): void {
    this.feedbackTone.set(event.tone);
    this.feedback.set(event.message);
  }

  protected reloadActiveTab(): void {
    this.healthTab()?.reload();
    this.jobsTab()?.reload();
    this.auditTab()?.reload();
    this.storageTab()?.reload();
  }
}
