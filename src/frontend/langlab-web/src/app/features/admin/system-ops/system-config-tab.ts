import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import {
  type FeatureFlagDto,
  type SystemSettingDto,
  SystemOperationsApiService,
} from '../../../core/admin/system-operations-api.service';
import { extractApiError, normalizeHttpError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiCheckbox, UiIcon } from '../../../shared/ui';
import { PendingRows } from '../pending-rows';
import { acceptsSetting, type SettingDraft } from './setting-draft';
import { SettingEditModal } from './setting-edit-modal';
import type { SystemOpsFeedbackEvent } from './system-jobs-tab';

@Component({
  selector: 'll-system-config-tab',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiCheckbox, UiIcon, SettingEditModal],
  template: `
    <div class="grid gap-5 lg:grid-cols-2">
      <ll-card>
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="sliders" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.featureFlagsTitle' | t }}
          </h2>
          @if (flagsResource.error()) {
            <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
          } @else {
            <div class="space-y-3">
              @for (flag of flags(); track flag.key) {
                <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                  <div class="flex items-start justify-between gap-3">
                    <div class="min-w-0">
                      <div class="font-mono text-xs font-bold text-[var(--color-text-primary)]">
                        {{ flag.key }}
                      </div>
                      <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">
                        {{ flag.description }}
                      </p>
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
              } @empty {
                <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                  {{ 'common.noResults' | t }}
                </p>
              }
            </div>
          }
        </div>
      </ll-card>

      <ll-card>
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="settings" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.systemSettingsTitle' | t }}
          </h2>
          @if (settingsResource.error()) {
            <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
          } @else {
            <div class="space-y-3">
              @for (setting of settings(); track setting.key) {
                <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2 text-xs">
                  <div class="flex items-center justify-between gap-2">
                    <span class="font-mono font-bold text-[var(--color-text-primary)]">
                      {{ setting.key }}
                    </span>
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
                <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                  {{ 'admin.settingsDeploymentManagedEmpty' | t }}
                </p>
              }
            </div>
          }
        </div>
      </ll-card>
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
  `,
})
export class SystemConfigTab {
  private readonly i18n = inject(I18nStore);
  private readonly api = inject(SystemOperationsApiService);

  readonly feedback = output<SystemOpsFeedbackEvent>();

  protected readonly pending = new PendingRows();
  protected readonly editingSetting = signal<SystemSettingDto | null>(null);
  private readonly drafts = signal(new Map<string, SettingDraft>());

  protected readonly flagsResource = rxResource({
    stream: () => this.api.listFeatureFlags(),
  });
  protected readonly settingsResource = rxResource({
    stream: () => this.api.listSystemSettings(),
  });

  protected readonly flags = computed(() =>
    this.flagsResource.hasValue() ? this.flagsResource.value() : [],
  );
  protected readonly settings = computed(() =>
    this.settingsResource.hasValue() ? this.settingsResource.value() : [],
  );

  reload(): void {
    this.flagsResource.reload();
    this.settingsResource.reload();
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

  protected async toggleFlag(flag: FeatureFlagDto, enabled: boolean): Promise<void> {
    if (!this.pending.start(flag.key)) return;
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const updated = await firstValueFrom(
        this.api.updateFeatureFlag(flag.key, enabled, flag.version),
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
        this.api.updateSystemSetting(setting.key, draft.value, draft.version),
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
}
