import { PendingRows } from '../pending-rows';
import { acceptsSetting, type SettingDraft } from './setting-draft';
import { rxResource } from '@angular/core/rxjs-interop';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { extractApiError, normalizeHttpError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { DependencyStatus, SystemOperationsApiService, FeatureFlagDto, SystemJobRunDto, SystemSettingDto } from '../../../core/admin/system-operations-api.service';
import {
  type BadgeTone,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiPageHeader,
  UiStatCard,
  UiTabItem,
  UiTabs,
} from '../../../shared/ui';

@Component({
  selector: 'll-admin-system-ops-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiPageHeader,
    UiStatCard,
    UiTabs,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'m4.systemOpsTitle' | t"
        [subtitle]="'m4.systemOpsSubtitle' | t"
      >
        <ll-icon headerIcon name="activity" [size]="22" />
        <ll-button headerActions variant="secondary" size="sm" (clicked)="reloadAll()">
          <ll-icon name="refresh" [size]="14" />
          {{ 'common.refresh' | t }}
        </ll-button>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs [ariaLabel]="'nav.adminSystemOps' | t" [items]="tabs()" [(activeId)]="activeTab">

      <!-- TAB 1: DEPENDENCY HEALTH -->
      @if (activeTab() === 'health') {
        @if (health(); as h) {
          <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
            @for (dep of h.dependencies; track dep.name) {
              <ll-card>
                <div class="space-y-2.5">
                  <div class="flex items-center justify-between gap-2">
                    <span class="font-extrabold text-sm text-[var(--color-text-primary)]">{{ dep.name }}</span>
                    <ll-badge
                      [tone]="healthTones[dep.status]"
                      [dot]="true"
                    >
                      {{ dep.status }}
                    </ll-badge>
                  </div>
                  <p class="text-xs text-[var(--color-text-secondary)]">{{ dep.detail }}</p>
                  <div class="text-[11px] font-mono text-[var(--color-text-muted)]">
                    {{ dep.latencyMs }} ms
                  </div>
                </div>
              </ll-card>
            }
          </div>
        }
      }

      <!-- TAB 2: BACKGROUND JOBS -->
      @if (activeTab() === 'jobs') {
        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="cpu" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.systemJobsTitle' | t }}
            </h2>
            <div class="space-y-2">
              @for (job of jobs(); track job.id) {
                <div class="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] p-3 text-xs">
                  <div class="space-y-0.5 min-w-0">
                    <div class="flex flex-wrap items-center gap-2">
                      <span class="font-extrabold text-[var(--color-text-primary)]">{{ job.jobType }}</span>
                      <ll-badge [tone]="job.status === 'Succeeded' ? 'success' : job.status === 'Failed' ? 'danger' : 'warning'" [dot]="true">
                        {{ job.status }}
                      </ll-badge>
                      <ll-badge tone="neutral">attempt #{{ job.attempt }}</ll-badge>
                    </div>
                    <div class="font-mono text-[11px] text-[var(--color-text-secondary)]">
                      key: {{ job.businessKey }} · trace: {{ job.traceId }}
                    </div>
                    @if (job.errorMessage) {
                      <div class="text-[var(--color-danger)]">{{ job.errorMessage }}</div>
                    }
                  </div>
                  <ll-button size="sm" variant="secondary" [disabled]="pending.has(job.id) || job.status !== 'Failed'" (clicked)="jobToRetry.set(job)">
                    <ll-icon name="rotate-ccw" [size]="13" />
                    {{ 'm4.retryJobBtn' | t }}
                  </ll-button>
                </div>
              }
            </div>
          </div>
        </ll-card>
      }

      <!-- TAB 3: FEATURE FLAGS & SETTINGS -->
      @if (activeTab() === 'config') {
        <div class="grid gap-5 lg:grid-cols-2">
          <ll-card>
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="sliders" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.featureFlagsTitle' | t }}
              </h2>
              <div class="space-y-3">
                @for (flag of flags(); track flag.key) {
                  <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                    <div class="flex items-start justify-between gap-3">
                      <div class="min-w-0">
                        <div class="font-mono text-xs font-bold text-[var(--color-text-primary)]">{{ flag.key }}</div>
                        <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">{{ flag.description }}</p>
                      </div>
                      <ll-badge tone="neutral">v{{ flag.version }}</ll-badge>
                    </div>
                    <ll-checkbox
                      variant="switch"
                      size="sm"
                      [checked]="flag.enabled"
                      [disabled]="pending.has(flag.key)"
                      [label]="(flag.enabled ? 'translations.enabled' : 'translations.disabled') | t"
                      (checkedChange)="toggleFlag(flag, $event)"
                    />
                  </div>
                }
              </div>
            </div>
          </ll-card>

          <ll-card>
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.systemSettingsTitle' | t }}
              </h2>
              <div class="space-y-3">
                @for (setting of settings(); track setting.key) {
                  <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2 text-xs">
                    <div class="flex items-center justify-between gap-2">
                      <span class="font-mono font-bold text-[var(--color-text-primary)]">{{ setting.key }}</span>
                      <div class="flex items-center gap-1.5">
                        @if (setting.isSecret) {
                          <ll-badge tone="warning">{{ 'controls.secret' | t }}</ll-badge>
                        }
                        <ll-badge tone="neutral">v{{ setting.version }}</ll-badge>
                      </div>
                    </div>
                    <div class="flex items-center justify-between gap-2">
                      <span class="font-mono text-[var(--color-text-secondary)] truncate">
                        {{ setting.isSecret ? '••••••••' : (setting.displayValue || '—') }}
                      </span>
                      <ll-button size="sm" variant="secondary" [disabled]="pending.has(setting.key)" (clicked)="openSettingModal(setting)">
                        <ll-icon name="edit" [size]="13" />
                        {{ 'common.edit' | t }}
                      </ll-button>
                    </div>
                  </div>
                }
              </div>
            </div>
          </ll-card>
        </div>
      }

      <!-- TAB 4: STORAGE & TELEMETRY -->
      @if (activeTab() === 'storage') {
        @if (storage(); as s) {
          <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <ll-stat-card [value]="formatBytes(s.mediaBytes)" [label]="'m4.mediaSizeKpi' | t" tone="primary">
              <ll-icon statIcon name="folder" [size]="20" />
            </ll-stat-card>
            <ll-stat-card [value]="s.usersCount" [label]="'nav.adminUsers' | t" tone="sky">
              <ll-icon statIcon name="users" [size]="20" />
            </ll-stat-card>
            <ll-stat-card [value]="s.knowledgeChunksCount" [label]="'m4.ragActiveChunksKpi' | t" tone="success">
              <ll-icon statIcon name="layers" [size]="20" />
            </ll-stat-card>
            <ll-stat-card [value]="s.auditEntriesCount" [label]="'m4.auditEntriesKpi' | t" tone="warm">
              <ll-icon statIcon name="shield" [size]="20" />
            </ll-stat-card>
          </div>
          <p class="text-xs text-[var(--color-text-muted)]">
            Media files: {{ s.mediaFilesCount }} · Courses: {{ s.coursesCount }} · Lessons: {{ s.lessonsCount }} · Checked: {{ s.checkedAtUtc | date: 'medium' : undefined : formatLocale() }}
          </p>
        }
      }
      <!-- TAB 5: IMMUTABLE AUDIT LOG & INCIDENT TRACE LOOKUP (#7) -->
      @if (activeTab() === 'audit') {
        <ll-card>
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-3">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.auditLogTitle' | t }}
              </h2>
              <div class="w-full sm:w-72">
                <ll-input
                  size="sm"
                  icon="search"
                  [(value)]="auditTraceFilter"
                  [placeholder]="'m4.auditTracePlaceholder' | t"
                />
              </div>
            </div>

            <div class="space-y-2">
              @for (entry of auditEntries(); track entry.id) {
                <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 text-xs space-y-1.5">
                  <div class="flex flex-wrap items-center justify-between gap-2">
                    <div class="flex flex-wrap items-center gap-2">
                      <ll-badge tone="primary">{{ entry.action }}</ll-badge>
                      <span class="font-mono text-[11px] text-[var(--color-text-secondary)]">trace: {{ entry.traceId }}</span>
                    </div>
                    <span class="text-[11px] text-[var(--color-text-muted)]">{{ entry.createdAtUtc | date: 'short' : undefined : formatLocale() }}</span>
                  </div>
                  @if (entry.oldValueJson || entry.newValueJson) {
                    <div class="grid gap-2 sm:grid-cols-2 font-mono text-[11px]">
                      @if (entry.oldValueJson) {
                        <div class="rounded-lg bg-[var(--color-surface-card)] border border-[var(--color-border)] p-2 break-all">
                          <span class="font-bold text-[var(--color-text-muted)]">{{ 'controls.old' | t }} </span>{{ entry.oldValueJson }}
                        </div>
                      }
                      @if (entry.newValueJson) {
                        <div class="rounded-lg bg-[var(--color-surface-card)] border border-[var(--color-border)] p-2 break-all">
                          <span class="font-bold text-[var(--color-primary)]">{{ 'controls.new' | t }} </span>{{ entry.newValueJson }}
                        </div>
                      }
                    </div>
                  }
                </div>
              } @empty {
                <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
              }
            </div>
          </div>
        </ll-card>
      }
      </ll-tabs>

      <!-- Edit System Setting Modal -->
      @if (editingSetting(); as setting) {
        <ll-modal labelledBy="edit-setting-modal-title" [busy]="pending.has(setting.key)" (dismissed)="closeSettingModal()">
          <form class="space-y-4" (submit)="saveSettingModal($event, setting)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="edit-setting-modal-title" class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2 min-w-0">
                <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)] shrink-0" />
                <span class="font-mono truncate">{{ setting.key }}</span>
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="pending.has(setting.key)" (clicked)="closeSettingModal()">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>
            <ll-field [label]="setting.key" fieldId="edit-sys-setting">
              <ll-input
                inputId="edit-sys-setting"
                [type]="setting.isSecret ? 'password' : 'text'"
                [value]="settingDraftValue(setting)"
                [disabled]="pending.has(setting.key)"
                (valueChange)="setDraftValue(setting, $event)"
              />
            </ll-field>
            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="pending.has(setting.key)" (clicked)="closeSettingModal()">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="pending.has(setting.key)" [disabled]="!hasDraft(setting.key)">
                {{ 'common.save' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <ll-confirm-dialog
        [open]="jobToRetry() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="retryJobMessage()"
        [confirmLabel]="'m4.retryJobBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [loading]="jobToRetry() !== null && pending.has(jobToRetry()!.id)"
        (confirmed)="confirmRetryJob()"
        (cancelled)="jobToRetry.set(null)"
      />
    </section>
  `,
})
export class AdminSystemOpsPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly systemOperationsApi = inject(SystemOperationsApiService);

  protected readonly healthTones: Readonly<Record<DependencyStatus, BadgeTone>> = {
    Healthy: 'success',
    Degraded: 'warning',
    Unavailable: 'danger',
    Disabled: 'neutral',
    Unconfigured: 'warning',
    Configured: 'sky',
  };
  protected readonly activeTab = signal('health');
  protected readonly auditTraceFilter = signal('');
  protected readonly editingSetting = signal<SystemSettingDto | null>(null);
  protected readonly jobToRetry = signal<SystemJobRunDto | null>(null);
  protected readonly retryJobMessage = computed(() => {
    const job = this.jobToRetry();
    if (!job) return '';
    const question = job.errorMessage === 'DeliveryUncertain' ? 'editor.retryUncertainEmail' : 'editor.retryJob';
    return this.i18n.translate(question, { key: job.businessKey });
  });
  protected readonly pending = new PendingRows();
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  private readonly drafts = signal(new Map<string, SettingDraft>());

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'health', label: this.i18n.translate('controls.deps'), iconName: 'activity' },
    { id: 'jobs', label: this.i18n.translate('controls.jobs'), iconName: 'cpu' },
    { id: 'config', label: this.i18n.translate('controls.flags'), iconName: 'sliders' },
    { id: 'audit', label: this.i18n.translate('controls.traces'), iconName: 'shield' },
    { id: 'storage', label: this.i18n.translate('controls.storage'), iconName: 'folder' },
  ]);

  private readonly healthResource = rxResource({
    params: () => this.activeTab() === 'health' ? true : undefined,
    stream: () => this.systemOperationsApi.getSystemHealth(),
  });
  private readonly storageResource = rxResource({
    params: () => this.activeTab() === 'storage' ? true : undefined,
    stream: () => this.systemOperationsApi.getSystemStorage(),
  });
  private readonly jobsResource = rxResource({
    params: () => this.activeTab() === 'jobs' ? true : undefined,
    stream: () => this.systemOperationsApi.listSystemJobs(30),
  });
  private readonly flagsResource = rxResource({
    params: () => this.activeTab() === 'config' ? true : undefined,
    stream: () => this.systemOperationsApi.listFeatureFlags(),
  });
  private readonly settingsResource = rxResource({
    params: () => this.activeTab() === 'config' ? true : undefined,
    stream: () => this.systemOperationsApi.listSystemSettings(),
  });
  private readonly auditResource = rxResource({
    params: () => this.activeTab() === 'audit' ? this.auditTraceFilter() : undefined,
    stream: ({ params }) => this.systemOperationsApi.listSystemAudit(params, 50),
  });

  protected readonly health = computed(() => this.healthResource.hasValue() ? this.healthResource.value() : null);
  protected readonly storage = computed(() => this.storageResource.hasValue() ? this.storageResource.value() : null);
  protected readonly jobs = computed(() => this.jobsResource.hasValue() ? this.jobsResource.value() : []);
  protected readonly flags = computed(() => this.flagsResource.hasValue() ? this.flagsResource.value() : []);
  protected readonly settings = computed(() => this.settingsResource.hasValue() ? this.settingsResource.value() : []);
  protected readonly auditEntries = computed(() => this.auditResource.hasValue() ? this.auditResource.value() : []);

  protected reloadAll(): void {
    this.healthResource.reload();
    this.storageResource.reload();
    this.jobsResource.reload();
    this.flagsResource.reload();
    this.settingsResource.reload();
    this.auditResource.reload();
  }

  protected settingDraftValue(s: SystemSettingDto): string {
    return this.drafts().get(s.key)?.value ?? (s.isSecret ? '' : s.displayValue);
  }

  protected setDraftValue(setting: SystemSettingDto, value: string) {
    this.drafts.update(rows => new Map(rows).set(setting.key, {
      value, version: rows.get(setting.key)?.version ?? setting.version,
    }));
  }

  protected hasDraft(key: string) { return this.drafts().has(key); }

  protected discard(key: string) {
    this.drafts.update(rows => {
      const next = new Map(rows);
      next.delete(key);
      return next;
    });
  }

  protected async toggleFlag(flag: FeatureFlagDto, enabled: boolean): Promise<void> {
    if (!this.pending.start(flag.key)) return;
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(this.systemOperationsApi.updateFeatureFlag(flag.key, enabled, flag.version));
      this.flagsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.flag', { key: updated.key, version: updated.version }));
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.pending.finish(flag.key);
    }
  }

  protected openSettingModal(setting: SystemSettingDto): void {
    this.editingSetting.set(setting);
  }

  protected closeSettingModal(): void {
    const current = this.editingSetting();
    if (current && this.pending.has(current.key)) return;
    if (current) this.discard(current.key);
    this.editingSetting.set(null);
  }

  protected async saveSettingModal(event: Event, setting: SystemSettingDto): Promise<void> {
    event.preventDefault();
    await this.saveSetting(setting);
    if (!this.hasDraft(setting.key)) {
      this.editingSetting.set(null);
    }
  }

  protected async saveSetting(setting: SystemSettingDto): Promise<void> {
    const draft = this.drafts().get(setting.key);
    if (!draft) return;
    if (draft.version !== setting.version || !acceptsSetting(setting, draft.value)) {
      this.feedbackTone.set('error');
      this.feedback.set(this.i18n.translate(draft.version !== setting.version ? 'editor.settingConflict' : 'editor.settingInvalid'));
      return;
    }
    if (!this.pending.start(setting.key)) return;
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(this.systemOperationsApi.updateSystemSetting(setting.key, draft.value, draft.version));
      this.discard(setting.key);
      this.settingsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.setting', { key: updated.key, version: updated.version }));
    } catch (err: unknown) {
      if (normalizeHttpError(err).status === 409) {
        this.settingsResource.reload();
        this.feedbackTone.set('error');
        this.feedback.set(this.i18n.translate('editor.settingConflict'));
      } else this.showError(err);
    } finally {
      this.pending.finish(setting.key);
    }
  }

  protected async confirmRetryJob(): Promise<void> {
    const job = this.jobToRetry();
    if (!job || job.status !== 'Failed' || this.pending.has(job.id)) return;
    if (!this.pending.start(job.id)) return;
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(this.systemOperationsApi.retrySystemJob(job.id));
      this.jobToRetry.set(null);
      this.jobsResource.reload();
      this.feedbackTone.set('success');
      this.feedback.set(
        res.wasIdempotentNoOp
          ? this.i18n.translate('notices.jobDone', { key: res.businessKey })
          : this.i18n.translate('notices.retried', { key: res.businessKey, count: res.attempt }),
      );
    } catch (err: unknown) {
      this.jobToRetry.set(null);
      this.showError(err);
    } finally {
      this.pending.finish(job.id);
    }
  }

  protected formatBytes(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
