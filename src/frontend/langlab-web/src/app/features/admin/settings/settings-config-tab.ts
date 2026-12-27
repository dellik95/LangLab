import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  type FeatureFlagDto,
  type SystemSettingDto,
  SystemOperationsApiService,
} from '../../../core/admin/system-operations-api.service';
import { extractApiError, normalizeHttpError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiIcon,
  UiInput,
} from '../../../shared/ui';
import { DEPENDENCY_HEALTH_TONES } from '../health-tones';
import { PendingRows } from '../pending-rows';
import { acceptsSetting, type SettingDraft } from '../system-ops/setting-draft';
import { SettingEditModal } from '../system-ops/setting-edit-modal';

export interface SettingsFeedbackEvent {
  readonly tone: 'success' | 'error' | 'info';
  readonly message: string | null;
}

@Component({
  selector: 'll-settings-config-tab',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiIcon,
    UiInput,
    SettingEditModal,
  ],
  template: `
    <div class="space-y-5">
      @if (health(); as h) {
        <ll-card>
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="flex flex-wrap items-center gap-2">
              <span
                class="text-xs font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)] flex items-center gap-1.5"
              >
                <ll-icon name="activity" [size]="14" class="text-[var(--color-primary)]" />
                {{ 'controls.deps' | t }}
              </span>
              @for (dep of h.dependencies; track dep.name) {
                <ll-badge [tone]="healthTones[dep.status]" [dot]="true">
                  {{ dep.name }} · {{ dep.status }}
                </ll-badge>
              }
            </div>
            <a
              routerLink="/admin/system"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline"
            >
              {{ 'admin.settingsOpenSystemOps' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
          </div>
        </ll-card>
      }

      <div class="grid gap-5 lg:grid-cols-12">
        <div class="lg:col-span-7">
          <ll-card>
            <div class="space-y-4">
              <div class="flex flex-wrap items-center justify-between gap-3">
                <h2
                  class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2"
                >
                  <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'm4.systemSettingsTitle' | t }}
                </h2>
                <div class="w-full sm:w-56">
                  <ll-input
                    size="sm"
                    icon="search"
                    [(value)]="settingsQuery"
                    [placeholder]="'admin.settingsSearchPlaceholder' | t"
                  />
                </div>
              </div>

              @if (settingCategories().length > 1) {
                <div class="flex flex-wrap gap-1.5">
                  <button
                    type="button"
                    class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                    [class]="
                      selectedCategory() === 'all'
                        ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                        : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]'
                    "
                    (click)="selectedCategory.set('all')"
                  >
                    {{ 'common.all' | t }} ({{ settings().length }})
                  </button>
                  @for (cat of settingCategories(); track cat) {
                    <button
                      type="button"
                      class="rounded-full px-2.5 py-1 text-xs font-semibold border transition-colors cursor-pointer"
                      [class]="
                        selectedCategory() === cat
                          ? 'border-[var(--color-primary)] bg-[var(--color-primary)] text-white'
                          : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]'
                      "
                      (click)="selectedCategory.set(cat)"
                    >
                      {{ cat }}
                    </button>
                  }
                </div>
              }

              @if (settingsResource.error()) {
                <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
              } @else {
                <div class="space-y-2.5">
                  @for (setting of filteredSettings(); track setting.key) {
                    <div
                      class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2 text-xs"
                    >
                      <div class="flex flex-wrap items-center justify-between gap-2">
                        <div class="flex flex-wrap items-center gap-1.5 min-w-0">
                          <span class="font-mono font-bold text-[var(--color-text-primary)] break-all">
                            {{ setting.key }}
                          </span>
                          <ll-badge tone="neutral">{{ setting.category }}</ll-badge>
                        </div>
                        <div class="flex items-center gap-1.5 shrink-0">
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
                        <ll-button
                          size="sm"
                          variant="secondary"
                          [disabled]="pending.has(setting.key)"
                          (clicked)="editingSetting.set(setting)"
                        >
                          <ll-icon name="edit" [size]="13" />
                          {{ 'common.edit' | t }}
                        </ll-button>
                      </div>
                    </div>
                  } @empty {
                    @if (!settingsResource.isLoading()) {
                      <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                        {{
                          (settings().length === 0
                            ? 'admin.settingsDeploymentManagedEmpty'
                            : 'common.noResults') | t
                        }}
                      </p>
                    }
                  }
                </div>
              }
            </div>
          </ll-card>
        </div>

        <div class="lg:col-span-5">
          <ll-card>
            <div class="space-y-4">
              <h2
                class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2"
              >
                <ll-icon name="sliders" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.featureFlagsTitle' | t }}
              </h2>
              @if (flagsResource.error()) {
                <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
              } @else {
                <div class="space-y-2.5">
                  @for (flag of flags(); track flag.key) {
                    <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                      <div class="flex items-start justify-between gap-2">
                        <div class="min-w-0">
                          <div class="font-mono text-xs font-bold text-[var(--color-text-primary)] break-all">
                            {{ flag.key }}
                          </div>
                          <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">
                            {{ flag.description }}
                          </p>
                        </div>
                        <div class="flex items-center gap-1 shrink-0">
                          @if (flag.targetLanguage) {
                            <ll-badge tone="sky">{{ flag.targetLanguage }}</ll-badge>
                          }
                          <ll-badge tone="neutral">v{{ flag.version }}</ll-badge>
                        </div>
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
                  } @empty {
                    @if (!flagsResource.isLoading()) {
                      <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                        {{ 'common.noResults' | t }}
                      </p>
                    }
                  }
                </div>
              }
            </div>
          </ll-card>
        </div>
      </div>

      <ll-setting-edit-modal
        [setting]="editingSetting()"
        [draftValue]="editingSetting() ? settingDraftValue(editingSetting()!) : ''"
        [busy]="editingSetting() !== null && pending.has(editingSetting()!.key)"
        [canSave]="editingSetting() !== null && hasDraft(editingSetting()!.key)"
        (draftValueChange)="editingSetting() && setDraftValue(editingSetting()!, $event)"
        (saved)="saveSetting($event)"
        (dismissed)="closeSettingModal()"
      />
    </div>
  `,
})
export class SettingsConfigTab {
  private readonly i18n = inject(I18nStore);
  private readonly systemOperationsApi = inject(SystemOperationsApiService);

  readonly feedback = output<SettingsFeedbackEvent>();

  protected readonly healthTones = DEPENDENCY_HEALTH_TONES;
  protected readonly pending = new PendingRows();
  protected readonly settingsQuery = signal('');
  protected readonly selectedCategory = signal('all');
  protected readonly editingSetting = signal<SystemSettingDto | null>(null);
  private readonly drafts = signal(new Map<string, SettingDraft>());

  protected readonly healthResource = rxResource({
    stream: () => this.systemOperationsApi.getSystemHealth(),
  });
  protected readonly settingsResource = rxResource({
    stream: () => this.systemOperationsApi.listSystemSettings(),
  });
  protected readonly flagsResource = rxResource({
    stream: () => this.systemOperationsApi.listFeatureFlags(),
  });

  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );
  protected readonly settings = computed(() =>
    this.settingsResource.hasValue() ? this.settingsResource.value() : [],
  );
  protected readonly flags = computed(() =>
    this.flagsResource.hasValue() ? this.flagsResource.value() : [],
  );

  protected readonly settingCategories = computed(() =>
    [...new Set(this.settings().map((s) => s.category))].sort(),
  );

  protected readonly filteredSettings = computed(() => {
    const query = this.settingsQuery().trim().toLowerCase();
    const cat = this.selectedCategory();
    return this.settings().filter((s) => {
      if (cat !== 'all' && s.category !== cat) return false;
      if (!query) return true;
      return (
        s.key.toLowerCase().includes(query) ||
        s.category.toLowerCase().includes(query) ||
        (!s.isSecret && s.displayValue.toLowerCase().includes(query))
      );
    });
  });

  reload(): void {
    this.healthResource.reload();
    this.settingsResource.reload();
    this.flagsResource.reload();
  }

  protected settingDraftValue(s: SystemSettingDto): string {
    return this.drafts().get(s.key)?.value ?? (s.isSecret ? '' : s.displayValue);
  }

  protected setDraftValue(setting: SystemSettingDto, value: string): void {
    this.drafts.update((rows) =>
      new Map(rows).set(setting.key, {
        value,
        version: rows.get(setting.key)?.version ?? setting.version,
      }),
    );
  }

  protected hasDraft(key: string): boolean {
    return this.drafts().has(key);
  }

  private discard(key: string): void {
    this.drafts.update((rows) => {
      const next = new Map(rows);
      next.delete(key);
      return next;
    });
  }

  protected closeSettingModal(): void {
    const current = this.editingSetting();
    if (current && this.pending.has(current.key)) return;
    if (current) this.discard(current.key);
    this.editingSetting.set(null);
  }

  protected async saveSetting(setting: SystemSettingDto): Promise<void> {
    const draft = this.drafts().get(setting.key);
    if (!draft) return;
    if (draft.version !== setting.version || !acceptsSetting(setting, draft.value)) {
      this.feedback.emit({
        tone: 'error',
        message: this.i18n.translate(
          draft.version !== setting.version ? 'editor.settingConflict' : 'editor.settingInvalid',
        ),
      });
      return;
    }
    if (!this.pending.start(setting.key)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const updated = await firstValueFrom(
        this.systemOperationsApi.updateSystemSetting(setting.key, draft.value, draft.version),
      );
      this.discard(setting.key);
      this.editingSetting.set(null);
      this.settingsResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('notices.setting', {
          key: updated.key,
          version: updated.version,
        }),
      });
    } catch (err: unknown) {
      if (normalizeHttpError(err).status === 409) {
        this.settingsResource.reload();
        this.feedback.emit({
          tone: 'error',
          message: this.i18n.translate('editor.settingConflict'),
        });
      } else {
        this.feedback.emit({
          tone: 'error',
          message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
        });
      }
    } finally {
      this.pending.finish(setting.key);
    }
  }

  protected async toggleFlag(flag: FeatureFlagDto, enabled: boolean): Promise<void> {
    if (!this.pending.start(flag.key)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const updated = await firstValueFrom(
        this.systemOperationsApi.updateFeatureFlag(flag.key, enabled, flag.version),
      );
      this.flagsResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('notices.flag', {
          key: updated.key,
          version: updated.version,
        }),
      });
    } catch (err: unknown) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(flag.key);
    }
  }
}
