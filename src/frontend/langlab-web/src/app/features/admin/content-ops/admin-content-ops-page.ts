import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router } from '@angular/router';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiIcon,
  UiPageHeader,
  type UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import { AdminTaxonomyTabComponent } from './admin-taxonomy-tab';
import { ContentExportTab } from './content-export-tab';
import { ContentImportTab } from './content-import-tab';
import { type ContentOpsFeedbackEvent, ContentQaTab } from './content-qa-tab';

const VALID_TABS = new Set(['qa', 'taxonomy', 'import', 'export']);

@Component({
  selector: 'll-admin-content-ops-page',
  imports: [
    AdminTaxonomyTabComponent,
    ContentExportTab,
    ContentImportTab,
    ContentQaTab,
    TranslatePipe,
    UiAlert,
    UiIcon,
    UiPageHeader,
    UiTabs,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.contentOpsTitle' | t"
        [subtitle]="'admin.contentOpsSubtitle' | t"
      >
        <ll-icon headerIcon name="folder" [size]="22" />
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs
        [ariaLabel]="'nav.adminContentOps' | t"
        [items]="tabs()"
        [activeId]="activeTab()"
        (activeIdChange)="selectTab($event)"
      >
        @switch (activeTab()) {
          @case ('qa') {
            <ll-content-qa-tab (feedback)="onFeedback($event)" />
          }
          @case ('taxonomy') {
            @defer (on immediate) {
              <ll-admin-taxonomy-tab />
            } @placeholder {
              <div class="min-h-24" aria-busy="true"></div>
            } @error {
              <p role="alert">{{ 'common.errorGeneric' | t }}</p>
            }
          }
          @case ('import') {
            <ll-content-import-tab [initialJson]="pendingImportJson()" (feedback)="onFeedback($event)" />
          }
          @case ('export') {
            <ll-content-export-tab (loadInImport)="sendExportToImport($event)" (feedback)="onFeedback($event)" />
          }
        }
      </ll-tabs>
    </section>
  `,
})
export class AdminContentOpsPage {
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  protected readonly pendingImportJson = signal('');

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'qa';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'qa', label: this.i18n.translate('controls.qa'), iconName: 'flag' },
    { id: 'taxonomy', label: this.i18n.translate('controls.taxonomy'), iconName: 'folder' },
    { id: 'import', label: this.i18n.translate('controls.import'), iconName: 'upload' },
    { id: 'export', label: this.i18n.translate('controls.export'), iconName: 'download' },
  ]);

  protected selectTab(tabId: string): void {
    if (!VALID_TABS.has(tabId)) return;
    this.feedback.set(null);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab: tabId === 'qa' ? null : tabId },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected onFeedback(event: ContentOpsFeedbackEvent): void {
    this.feedbackTone.set(event.tone);
    this.feedback.set(event.message);
  }

  protected sendExportToImport(json: string): void {
    this.pendingImportJson.set(json);
    this.selectTab('import');
  }
}
