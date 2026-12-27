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
  UiStateBox,
} from '../../../shared/ui';
import { PendingRows } from '../pending-rows';
import { acceptsSetting, type SettingDraft } from '../system-ops/setting-draft';
import { SettingEditModal } from '../system-ops/setting-edit-modal';
import {
  getOidcProviderMeta,
  partitionFeatureFlags,
  partitionSettings,
} from './settings-classification';
import type { SettingsFeedbackEvent } from './settings-config-tab';

@Component({
  selector: 'll-settings-security-tab',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiIcon,
    UiStateBox,
    SettingEditModal,
  ],
  template: `
    <div class="space-y-6">
      <div class="grid gap-5 lg:grid-cols-12">
        <!-- Section 1: External Sign-In Providers (OIDC / SSO) -->
        <div class="lg:col-span-6">
          <ll-card>
            <div class="space-y-4">
              <div class="space-y-1">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="key" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.securityOidcTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.securityOidcHint' | t }}
                </p>
              </div>

              @if (flagsResource.isLoading() && securityFlags().length === 0) {
                <ll-state-box kind="loading" [title]="'common.loading' | t" />
              } @else if (flagsResource.error()) {
                <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
              } @else {
                <div class="space-y-2.5">
                  @for (flag of securityFlags(); track flag.key) {
                    <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2.5">
                      <div class="flex items-start justify-between gap-2">
                        <div class="min-w-0 space-y-0.5">
                          <div class="flex flex-wrap items-center gap-1.5">
                            <span class="text-sm font-bold text-[var(--color-text-primary)]">
                              {{ oidcLabel(flag) }}
                            </span>
                            @if (oidcBadge(flag); as providerBadge) {
                              <ll-badge tone="sky">{{ providerBadge }}</ll-badge>
                            }
                          </div>
                          <p class="text-xs text-[var(--color-text-secondary)]">
                            {{ oidcHint(flag) }}
                          </p>
                          <div class="font-mono text-[11px] text-[var(--color-text-muted)]">
                            {{ flag.key }}
                          </div>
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
                      {{ 'admin.securityOidcEmpty' | t }}
                    </p>
                  }
                </div>
              }
            </div>
          </ll-card>
        </div>

        <!-- Section 2: Security & Secret Parameters -->
        <div class="lg:col-span-6">
          <ll-card>
            <div class="space-y-4">
              <div class="space-y-1">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="lock" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.securitySecretsTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.securitySecretsHint' | t }}
                </p>
              </div>

              @if (settingsResource.isLoading() && securitySettings().length === 0) {
                <ll-state-box kind="loading" [title]="'common.loading' | t" />
              } @else if (settingsResource.error()) {
                <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
              } @else {
                <div class="space-y-2.5">
                  @for (setting of securitySettings(); track setting.key) {
                    <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2 text-xs">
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
                    <p class="py-6 text-center text-xs text-[var(--color-text-muted)]">
                      {{ 'admin.securitySecretsEmpty' | t }}
                    </p>
                  }
                </div>
              }
            </div>
          </ll-card>
        </div>
      </div>

      <!-- Section 3: Governance, RBAC & Audit Quick Access -->
      <div class="grid gap-4 md:grid-cols-3">
        <ll-card>
          <div class="space-y-2">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="shield" [size]="16" class="text-[var(--color-primary)]" />
              {{ 'nav.adminRoles' | t }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'admin.rolesSubtitle' | t }}
            </p>
            <a
              routerLink="/admin/users"
              [queryParams]="{ tab: 'roles' }"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline pt-1"
            >
              {{ 'admin.securityOpenRoles' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-2">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="file-text" [size]="16" class="text-[var(--color-primary)]" />
              {{ 'm4.auditLogTitle' | t }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'admin.securityAuditCardHint' | t }}
            </p>
            <a
              routerLink="/admin/system"
              [queryParams]="{ tab: 'audit' }"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline pt-1"
            >
              {{ 'admin.securityOpenAudit' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-2">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="alert-triangle" [size]="16" class="text-[var(--color-primary)]" />
              {{ 'controls.reports' | t }}
            </h3>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'admin.securitySafetyCardHint' | t }}
            </p>
            <a
              routerLink="/admin/ai"
              [queryParams]="{ tab: 'reports' }"
              class="inline-flex items-center gap-1 text-xs font-semibold text-[var(--color-primary)] hover:underline pt-1"
            >
              {{ 'admin.securityOpenSafety' | t }}
              <ll-icon name="arrow-right" [size]="13" />
            </a>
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
    </div>
  `,
})
export class SettingsSecurityTab {
  private readonly i18n = inject(I18nStore);
  private readonly systemOperationsApi = inject(SystemOperationsApiService);

  readonly feedback = output<SettingsFeedbackEvent>();

  protected readonly pending = new PendingRows();
  protected readonly editingSetting = signal<SystemSettingDto | null>(null);
  private readonly drafts = signal(new Map<string, SettingDraft>());

  protected readonly settingsResource = rxResource({
    stream: () => this.systemOperationsApi.listSystemSettings(),
  });
  protected readonly flagsResource = rxResource({
    stream: () => this.systemOperationsApi.listFeatureFlags(),
  });

  protected readonly securitySettings = computed(
    () => partitionSettings(this.settingsResource.hasValue() ? this.settingsResource.value() : []).security,
  );
  protected readonly securityFlags = computed(
    () => partitionFeatureFlags(this.flagsResource.hasValue() ? this.flagsResource.value() : []).security,
  );

  reload(): void {
    this.settingsResource.reload();
    this.flagsResource.reload();
  }

  protected oidcLabel(flag: FeatureFlagDto): string {
    const meta = getOidcProviderMeta(flag.key);
    return meta ? this.i18n.translate(meta.labelKey) : flag.key;
  }

  protected oidcHint(flag: FeatureFlagDto): string {
    const meta = getOidcProviderMeta(flag.key);
    return meta ? this.i18n.translate(meta.hintKey) : flag.description;
  }

  protected oidcBadge(flag: FeatureFlagDto): string | null {
    return getOidcProviderMeta(flag.key)?.badge ?? null;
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
