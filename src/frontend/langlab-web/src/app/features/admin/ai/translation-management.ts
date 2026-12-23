import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom, forkJoin } from 'rxjs';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { UiAlert, UiButton, UiCard } from '../../../shared/ui';
import { AdminAiApiService, TranslationRoutePreview, TranslationSettings } from './admin-ai-api.service';
import { StandardTranslationForm } from './standard-translation-form';
import { TranslationProviderForm } from './translation-provider-form';
import { TranslationSearch } from './translation-search';

function byPriority(left: TranslationSettings, right: TranslationSettings): number {
  return left.priority - right.priority || left.name.localeCompare(right.name);
}

@Component({
  selector: 'll-translation-management',
  imports: [TranslatePipe, UiAlert, UiButton, UiCard, StandardTranslationForm, TranslationProviderForm, TranslationSearch],
  templateUrl: './translation-management.html',
})
export class TranslationManagement {
  private readonly api = inject(AdminAiApiService);
  protected readonly registry = inject(LanguageRegistryStore);
  protected readonly settings = rxResource({
    stream: () => forkJoin({ rules: this.api.translationRules(), providers: this.api.translationProviders() }),
  });
  protected readonly usage = rxResource({ stream: () => this.api.translationUsage() });
  protected readonly providers = linkedSignal(() =>
    this.settings.hasValue() ? [...this.settings.value().providers].sort(byPriority) : []);
  protected readonly providerNames = computed(() => this.providers().map(item => item.name));
  protected readonly settingsError = computed(() =>
    this.settings.error() ? normalizeHttpError(this.settings.error()) : null);
  protected readonly usageError = computed(() => this.usage.error() ? normalizeHttpError(this.usage.error()) : null);

  protected readonly previewSource = signal('es');
  protected readonly previewTarget = signal('uk');
  protected readonly previewOperation = signal<'plain' | 'contextual' | 'explain'>('plain');
  protected readonly previewGuest = signal(false);
  protected readonly previewLoading = signal(false);
  protected readonly previewResult = signal<TranslationRoutePreview | null>(null);
  protected readonly previewError = signal<string | null>(null);

  protected updateProvider(provider: TranslationSettings): void {
    this.providers.update(rows => rows.map(row => row.name === provider.name ? provider : row).sort(byPriority));
  }

  protected reloadProviders(): void {
    this.settings.reload();
  }

  protected async runRoutePreview(): Promise<void> {
    this.previewLoading.set(true);
    this.previewError.set(null);
    try {
      const result = await firstValueFrom(this.api.previewTranslationRoute({
        sourceLanguage: this.previewSource(),
        targetLanguage: this.previewTarget(),
        operation: this.previewOperation(),
        isGuest: this.previewGuest(),
      }));
      this.previewResult.set(result);
    } catch (error: unknown) {
      this.previewError.set(normalizeHttpError(error).detail || 'translations.failed');
    } finally {
      this.previewLoading.set(false);
    }
  }

  protected retry(): void {
    if (this.settings.error()) this.settings.reload();
    if (this.registry.failed()) this.registry.reload();
  }
}
