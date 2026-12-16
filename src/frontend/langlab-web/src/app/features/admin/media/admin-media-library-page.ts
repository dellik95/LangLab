import { I18nStore } from '../../../core/i18n/i18n.store';
import { rxResource } from '@angular/core/rxjs-interop';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../shared/ui';
import { AdminCmsApiService, MediaAssetDto } from '../admin-cms-api.service';

@Component({
  selector: 'll-admin-media-library-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiSelect,
    UiTextarea,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.mediaTitle' | t"
        [subtitle]="'admin.mediaSubtitle' | t"
      >
        <ll-icon headerIcon name="image" [size]="22" />
        <label
          headerActions
          class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2 text-sm font-semibold text-white shadow-sm hover:opacity-95 cursor-pointer"
        >
          <ll-icon name="upload" [size]="16" />
          {{ 'admin.mediaUploadBtn' | t }}
          <input
            type="file"
            class="sr-only"
            accept="image/png,image/jpeg,image/webp,audio/mpeg,audio/wav,audio/ogg,audio/webm,application/pdf"
            (change)="onFileSelected($event)"
          />
        </label>
      </ll-page-header>

      @if (mediaResource.error()) {
        <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
        <ll-button variant="secondary" (clicked)="mediaResource.reload()">{{ 'common.retry' | t }}</ll-button>
      }
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Upload Metadata Bar -->
      <ll-card>
        <div class="grid gap-3 sm:grid-cols-3 items-end">
          <ll-field [label]="'admin.mediaAltText' | t" fieldId="upload-alt">
            <ll-input
              inputId="upload-alt"
              [(value)]="uploadAltText"
              [placeholder]="'admin.mediaAltPlaceholder' | t"
            />
          </ll-field>
          <ll-field [label]="'admin.courseTargetLanguage' | t" fieldId="upload-lang">
            <ll-select inputId="upload-lang" [options]="languageOptions()" [(value)]="uploadLanguage" />
          </ll-field>
          <div class="text-xs text-[var(--color-text-secondary)]">
            {{ 'admin.mediaAllowedFormatsHint' | t }}
          </div>
        </div>
      </ll-card>

      <!-- Filters -->
      <div class="grid gap-3 sm:grid-cols-3">
        <ll-input
          type="search"
          icon="search"
          [clearable]="true"
          [(value)]="search"
          [placeholder]="'common.search' | t"
        />
        <ll-select [options]="kindFilterOptions()" [(value)]="kindFilter" icon="filter" />
        <ll-select [options]="languageFilterOptions()" [(value)]="langFilter" icon="globe" />
      </div>

      <!-- Asset Grid -->
      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        @for (asset of assets(); track asset.id) {
          <ll-card>
            <div class="space-y-3">
              <div class="relative aspect-video rounded-xl overflow-hidden border border-[var(--color-border)] bg-[var(--color-surface-canvas)] flex items-center justify-center">
                @if (asset.kind === 'Image') {
                  <img
                    [src]="asset.publicUrl"
                    [alt]="asset.altText || asset.fileName"
                    class="h-full w-full object-cover"
                  />
                } @else if (asset.kind === 'Audio') {
                  <div class="p-4 w-full space-y-2 text-center">
                    <ll-icon name="activity" [size]="28" class="mx-auto text-[var(--color-primary)]" />
                    <audio controls [src]="asset.publicUrl" class="w-full"></audio>
                  </div>
                } @else {
                  <div class="p-4 text-center space-y-1">
                    <ll-icon name="file-text" [size]="32" class="mx-auto text-[var(--color-primary)]" />
                    <span class="block text-xs font-mono text-[var(--color-text-secondary)]">{{ asset.mimeType }}</span>
                  </div>
                }
              </div>

              <div class="space-y-1">
                <div class="flex items-center justify-between gap-2">
                  <span class="font-bold text-sm text-[var(--color-text-primary)] truncate">{{ asset.fileName }}</span>
                  <ll-badge tone="success">{{ asset.scanStatus }}</ll-badge>
                </div>
                <div class="text-xs text-[var(--color-text-secondary)]">
                  {{ asset.kind }} · {{ formatSize(asset.sizeBytes) }} · {{ asset.createdAtUtc | date: 'shortDate' : undefined : formatLocale() }}
                </div>
                @if (asset.altText) {
                  <p class="text-xs text-[var(--color-text-secondary)] truncate">Alt: {{ asset.altText }}</p>
                }
              </div>

              @if (editingId() === asset.id) {
                <div class="space-y-2.5 pt-2 border-t border-[var(--color-border)]">
                  <ll-input [(value)]="editAltText" [placeholder]="'admin.mediaAltPlaceholder' | t" size="sm" />
                  <ll-textarea [(value)]="editTranscript" [rows]="2" [placeholder]="'controls.transcript' | t" />
                  <div class="flex justify-end gap-1.5">
                    <ll-button size="sm" variant="ghost" (clicked)="editingId.set(null)">
                      {{ 'common.cancel' | t }}
                    </ll-button>
                    <ll-button size="sm" variant="primary" [loading]="busy()" (clicked)="saveMetadata(asset)">
                      {{ 'common.save' | t }}
                    </ll-button>
                  </div>
                </div>
              } @else {
                <div class="flex flex-wrap items-center justify-between gap-1.5 pt-2 border-t border-[var(--color-border)]">
                  <div class="flex items-center gap-1.5">
                    <ll-button size="sm" variant="secondary" (clicked)="copyUrl(asset.publicUrl)">
                      <ll-icon name="copy" [size]="13" />
                      URL
                    </ll-button>
                    <ll-button size="sm" variant="secondary" (clicked)="startEdit(asset)">
                      <ll-icon name="edit" [size]="13" />
                      {{ 'common.edit' | t }}
                    </ll-button>
                  </div>
                  <ll-button size="sm" variant="danger" [disabled]="busy()" (clicked)="deleteAsset(asset)">
                    <ll-icon name="trash" [size]="13" />
                  </ll-button>
                </div>
              }
            </div>
          </ll-card>
        } @empty {
          <div class="sm:col-span-2 lg:col-span-3 py-12 text-center text-sm text-[var(--color-text-muted)]">
            {{ 'common.noResults' | t }}
          </div>
        }
      </div>
    </section>
  `,
})
export class AdminMediaLibraryPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly cmsApi = inject(AdminCmsApiService);

  protected readonly search = signal('');
  protected readonly kindFilter = signal('all');
  protected readonly langFilter = signal('all');
  protected readonly uploadAltText = signal('');
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly uploadLanguage = linkedSignal<readonly UiSelectOption[], string>({
    source: () => this.languageOptions(),
    computation: (options, previous) =>
      options.find(option => option.value === previous?.value)?.value ?? options[0]?.value ?? '',
  });

  protected readonly editingId = signal<string | null>(null);
  protected readonly editAltText = signal('');
  protected readonly editTranscript = signal('');
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly kindFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allKinds') },
    { value: 'Image', label: 'Images' },
    { value: 'Audio', label: 'Audio' },
    { value: 'Document', label: 'Documents (PDF)' },
  ]);

  protected readonly languageOptions = computed<readonly UiSelectOption[]>(() => {
    const targets = this.registry.languageOptions();
    const locales = this.registry.instructionLocales().filter(value => !targets.some(o => o.value === value));
    return [...targets, ...locales.map(value => ({
      value, label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
    }))];
  });

  protected readonly languageFilterOptions = computed(() => [
    { value: 'all', label: this.i18n.translate('controls.allLanguages') },
    ...this.languageOptions(),
  ]);

  protected readonly mediaResource = rxResource({
    params: () => ({
      search: this.search(),
      kind: this.kindFilter(),
      language: this.langFilter(),
    }),
    stream: ({ params }) => this.cmsApi.queryMedia(params),
  });

  protected readonly assets = computed(() => this.mediaResource.hasValue() ? this.mediaResource.value().items : []);

  protected async onFileSelected(event: Event): Promise<void> {
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0];
    if (!file) return;

    this.busy.set(true);
    this.feedback.set(null);
    try {
      const formData = new FormData();
      formData.append('file', file);
      if (this.uploadAltText().trim()) formData.append('altText', this.uploadAltText().trim());
      if (this.uploadLanguage()) formData.append('language', this.uploadLanguage());

      const uploaded = await firstValueFrom(this.cmsApi.uploadMedia(formData));
      this.uploadAltText.set('');
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.uploaded', { name: uploaded.fileName, status: uploaded.scanStatus }));
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      inputEl.value = '';
      this.busy.set(false);
    }
  }

  protected startEdit(asset: MediaAssetDto): void {
    this.editingId.set(asset.id);
    this.editAltText.set(asset.altText ?? '');
    this.editTranscript.set(asset.transcriptText ?? '');
  }

  protected async saveMetadata(asset: MediaAssetDto): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(
        this.cmsApi.updateMediaMetadata(asset.id, {
          altText: this.editAltText().trim() || null,
          language: asset.language,
          transcriptText: this.editTranscript().trim() || null,
          subtitlesVtt: asset.subtitlesVtt,
        }),
      );
      this.editingId.set(null);
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteAsset(asset: MediaAssetDto): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.cmsApi.deleteMedia(asset.id));
      this.feedbackTone.set('info');
      this.feedback.set(this.i18n.translate('notices.deleted', { name: asset.fileName }));
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected copyUrl(url: string): void {
    navigator.clipboard?.writeText(url);
    this.feedbackTone.set('info');
    this.feedback.set(this.i18n.translate('notices.copied', { url }));
  }

  protected formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, 'Upload failed.'));
  }
}
