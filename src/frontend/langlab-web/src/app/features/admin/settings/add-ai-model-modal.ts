import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiSelect,
  type UiSelectOption,
} from '../../../shared/ui';
import {
  AI_PROVIDER_NAMES,
  AZURE_DEPLOYMENT_LIMITS,
  AZURE_DEPLOYMENT_SKUS,
  AdminAiApiService,
  type AdminAiModelActionResultDto,
  type AdminAiRuntimeDto,
} from '../ai/admin-ai-api.service';

type AddModelProviderTab = typeof AI_PROVIDER_NAMES.ollama | typeof AI_PROVIDER_NAMES.azureAi;

@Component({
  selector: 'll-add-ai-model-modal',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiCheckbox,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiSelect,
  ],
  template: `
    <ll-modal [labelledBy]="titleId" [busy]="submitting()" size="lg" (dismissed)="closed.emit()">
      <div class="flex items-start justify-between gap-3">
        <div class="space-y-1">
          <h3 [id]="titleId" class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="plus" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'admin.aiAddModelModalTitle' | t }}
          </h3>
          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'admin.aiAddModelModalSubtitle' | t }}
          </p>
        </div>
        <button
          type="button"
          class="inline-flex h-8 w-8 items-center justify-center rounded-lg text-[var(--color-text-muted)] hover:bg-[var(--color-surface-canvas)] hover:text-[var(--color-text-primary)] disabled:opacity-40 cursor-pointer"
          [disabled]="submitting()"
          [attr.aria-label]="'common.close' | t"
          (click)="closed.emit()"
        >
          <ll-icon name="x" [size]="16" />
        </button>
      </div>

      <div class="flex gap-2 border-b border-[var(--color-border)] pb-3">
        <button
          type="button"
          class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer disabled:opacity-50"
          [disabled]="submitting()"
          [class]="
            activeTab() === providerNames.ollama
              ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
              : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]/50'
          "
          (click)="selectTab(providerNames.ollama)"
        >
          <ll-icon name="cpu" [size]="14" />
          {{ 'admin.aiAddOllamaTab' | t }}
        </button>
        <button
          type="button"
          class="inline-flex items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-semibold transition-colors cursor-pointer disabled:opacity-50"
          [disabled]="submitting()"
          [class]="
            activeTab() === providerNames.azureAi
              ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
              : 'border-[var(--color-border)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]/50'
          "
          (click)="selectTab(providerNames.azureAi)"
        >
          <ll-icon name="cloud-ai" [size]="14" />
          {{ 'admin.aiAddAzureTab' | t }}
        </button>
      </div>

      @if (errorMessage(); as err) {
        <ll-alert tone="error" [message]="err" />
      }

      @if (activeTab() === providerNames.ollama) {
        <div class="space-y-4">
          @if (!ollamaStatus()?.endpointConfigured) {
            <ll-alert tone="warning" [message]="'admin.aiOllamaNotConfiguredWarning' | t" />
          } @else if (ollamaStatus()?.reachable === false) {
            <ll-alert tone="warning" [message]="'admin.aiOllamaOfflineWarning' | t" />
          }

          <ll-field
            fieldId="ai-ollama-model-tag"
            [label]="'admin.aiOllamaModelTagLabel' | t"
            [hint]="'admin.aiOllamaModelTagHint' | t"
            [required]="true"
          >
            <ll-input
              [(value)]="ollamaModel"
              [monospace]="true"
              [disabled]="submitting()"
              placeholder="qwen2.5:7b-instruct"
            />
          </ll-field>

          <ll-checkbox
            [(checked)]="ollamaSetAsDefault"
            [disabled]="submitting() || !isOllamaActive()"
            [label]="'admin.aiSetModelAsDefaultLabel' | t"
            [description]="
              (isOllamaActive()
                ? 'admin.aiSetModelAsDefaultHint'
                : 'admin.aiSetModelAsDefaultInactiveHint') | t
            "
          />

          <div class="flex items-center justify-end gap-2 pt-2">
            <ll-button variant="secondary" size="sm" [disabled]="submitting()" (clicked)="closed.emit()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button
              variant="primary"
              size="sm"
              [loading]="submitting()"
              [disabled]="!canSubmitOllama()"
              (clicked)="submitOllamaPull()"
            >
              <ll-icon name="download" [size]="14" />
              {{ (submitting() ? 'admin.aiPullingModelButton' : 'admin.aiPullModelButton') | t }}
            </ll-button>
          </div>
        </div>
      } @else {
        <div class="space-y-4">
          @if (!azureStatus()?.canManageModels) {
            <ll-alert tone="warning" [message]="'admin.aiAzureArmNotConfiguredWarning' | t" />
          }

          <div class="grid gap-3 sm:grid-cols-2">
            <ll-field
              fieldId="ai-azure-deployment-name"
              [label]="'admin.aiAzureDeploymentNameLabel' | t"
              [hint]="'admin.aiAzureDeploymentNameHint' | t"
              [required]="true"
            >
              <ll-input
                [(value)]="azureDeploymentName"
                [monospace]="true"
                [disabled]="submitting()"
                placeholder="gpt-4o-mini-prod"
              />
            </ll-field>

            <ll-field
              fieldId="ai-azure-base-model"
              [label]="'admin.aiAzureBaseModelLabel' | t"
              [hint]="'admin.aiAzureBaseModelHint' | t"
              [required]="true"
            >
              <ll-input
                [(value)]="azureModelName"
                [monospace]="true"
                [disabled]="submitting()"
                placeholder="gpt-4o-mini"
              />
            </ll-field>
          </div>

          <div class="grid gap-3 sm:grid-cols-3">
            <ll-field fieldId="ai-azure-model-version" [label]="'admin.aiAzureModelVersionLabel' | t">
              <ll-input
                [(value)]="azureModelVersion"
                [monospace]="true"
                [disabled]="submitting()"
                placeholder="2024-07-18"
              />
            </ll-field>

            <ll-field fieldId="ai-azure-sku" [label]="'admin.aiAzureSkuLabel' | t" [required]="true">
              <ll-select
                [options]="azureSkuOptions"
                [(value)]="azureSkuName"
                [disabled]="submitting()"
              />
            </ll-field>

            <ll-field fieldId="ai-azure-capacity" [label]="'admin.aiAzureCapacityLabel' | t" [required]="true">
              <ll-input
                type="number"
                [(value)]="azureSkuCapacity"
                [min]="azureLimits.minCapacity"
                [max]="azureLimits.maxCapacity"
                [disabled]="submitting()"
              />
            </ll-field>
          </div>

          <ll-checkbox
            [(checked)]="azureSetAsDefault"
            [disabled]="submitting() || !isAzureActive()"
            [label]="'admin.aiSetModelAsDefaultLabel' | t"
            [description]="
              (isAzureActive()
                ? 'admin.aiSetModelAsDefaultHint'
                : 'admin.aiSetModelAsDefaultInactiveHint') | t
            "
          />

          <div class="flex items-center justify-end gap-2 pt-2">
            <ll-button variant="secondary" size="sm" [disabled]="submitting()" (clicked)="closed.emit()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button
              variant="primary"
              size="sm"
              [loading]="submitting()"
              [disabled]="!canSubmitAzure()"
              (clicked)="submitAzureDeployment()"
            >
              <ll-icon name="cloud-ai" [size]="14" />
              {{ (submitting() ? 'admin.aiCreatingDeploymentButton' : 'admin.aiCreateDeploymentButton') | t }}
            </ll-button>
          </div>
        </div>
      }
    </ll-modal>
  `,
})
export class AddAiModelModal {
  private readonly aiApi = inject(AdminAiApiService);
  private readonly i18n = inject(I18nStore);

  readonly runtime = input.required<AdminAiRuntimeDto>();
  readonly completed = output<AdminAiModelActionResultDto>();
  readonly closed = output<void>();

  protected readonly titleId = 'll-add-ai-model-modal-title';
  protected readonly providerNames = AI_PROVIDER_NAMES;
  protected readonly azureLimits = AZURE_DEPLOYMENT_LIMITS;
  protected readonly azureSkuOptions: readonly UiSelectOption[] = AZURE_DEPLOYMENT_SKUS.map((sku) => ({
    value: sku,
    label: sku,
  }));

  protected readonly activeTab = linkedSignal<AddModelProviderTab>(() =>
    this.runtime().activeProvider.toLowerCase() === AI_PROVIDER_NAMES.azureAi.toLowerCase()
      ? AI_PROVIDER_NAMES.azureAi
      : AI_PROVIDER_NAMES.ollama,
  );

  protected readonly ollamaModel = signal('');
  protected readonly ollamaSetAsDefault = signal(true);

  protected readonly azureDeploymentName = signal('');
  protected readonly azureModelName = signal('');
  protected readonly azureModelVersion = signal('');
  protected readonly azureSkuName = signal<string>(AZURE_DEPLOYMENT_LIMITS.defaultSku);
  protected readonly azureSkuCapacity = signal(String(AZURE_DEPLOYMENT_LIMITS.defaultCapacity));
  protected readonly azureSetAsDefault = signal(true);

  protected readonly submitting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly ollamaStatus = computed(() =>
    this.runtime().providers.find((p) => p.name === AI_PROVIDER_NAMES.ollama) ?? null,
  );
  protected readonly azureStatus = computed(() =>
    this.runtime().providers.find((p) => p.name === AI_PROVIDER_NAMES.azureAi) ?? null,
  );
  protected readonly isOllamaActive = computed(() => this.ollamaStatus()?.isActive === true);
  protected readonly isAzureActive = computed(() => this.azureStatus()?.isActive === true);

  protected readonly canSubmitOllama = computed(
    () => !this.submitting() && this.ollamaModel().trim().length > 0,
  );

  protected readonly canSubmitAzure = computed(() => {
    if (this.submitting()) return false;
    const capacity = Number(this.azureSkuCapacity());
    return (
      this.azureDeploymentName().trim().length >= 2 &&
      this.azureModelName().trim().length >= 2 &&
      Number.isInteger(capacity) &&
      capacity >= AZURE_DEPLOYMENT_LIMITS.minCapacity &&
      capacity <= AZURE_DEPLOYMENT_LIMITS.maxCapacity
    );
  });

  protected selectTab(tab: AddModelProviderTab): void {
    this.activeTab.set(tab);
    this.errorMessage.set(null);
  }

  protected async submitOllamaPull(): Promise<void> {
    if (!this.canSubmitOllama()) return;
    this.submitting.set(true);
    this.errorMessage.set(null);
    try {
      const result = await firstValueFrom(
        this.aiApi.pullOllamaModel({
          model: this.ollamaModel().trim(),
          setAsDefault: this.isOllamaActive() && this.ollamaSetAsDefault(),
        }),
      );
      this.completed.emit(result);
    } catch (err: unknown) {
      this.errorMessage.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.submitting.set(false);
    }
  }

  protected async submitAzureDeployment(): Promise<void> {
    if (!this.canSubmitAzure()) return;
    this.submitting.set(true);
    this.errorMessage.set(null);
    try {
      const version = this.azureModelVersion().trim();
      const result = await firstValueFrom(
        this.aiApi.createAzureDeployment({
          deploymentName: this.azureDeploymentName().trim(),
          modelName: this.azureModelName().trim(),
          modelVersion: version.length > 0 ? version : null,
          skuName: this.azureSkuName(),
          skuCapacity: Number(this.azureSkuCapacity()),
          setAsDefault: this.isAzureActive() && this.azureSetAsDefault(),
        }),
      );
      this.completed.emit(result);
    } catch (err: unknown) {
      this.errorMessage.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.submitting.set(false);
    }
  }
}
