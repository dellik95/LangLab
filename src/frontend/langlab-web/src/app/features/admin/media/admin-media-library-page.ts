import { PendingRows } from '../pending-rows';
import { AdminPager, adminList } from '../admin-list';
import { mediaAccept, maxAltLength, mediaPayload, validMedia } from './media-upload';
import { MediaAssetDto, MediaApiService } from './media-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, linkedSignal, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../shared/ui';

@Component({
  selector: 'll-admin-media-library-page',
  imports: [
    AdminPager,
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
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
        <ll-button headerActions variant="primary" (clicked)="openUploadModal()">
          <ll-icon name="upload" [size]="16" />
          {{ 'admin.mediaUploadBtn' | t }}
        </ll-button>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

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
                <ll-button size="sm" variant="danger" [disabled]="pending.has(asset.id)" (clicked)="assetToDelete.set(asset)">
                  <ll-icon name="trash" [size]="13" />
                </ll-button>
              </div>
            </div>
          </ll-card>
        } @empty {
          <div class="sm:col-span-2 lg:col-span-3 py-12 text-center text-sm text-[var(--color-text-muted)]">
            {{ 'common.noResults' | t }}
          </div>
        }
      </div>
      <ll-admin-pager [data]="mediaResource.result()" [loading]="mediaResource.loading()" [failed]="mediaResource.error()"
        (go)="mediaResource.page.set($event)" (retry)="mediaResource.reload()" />

      <!-- Upload Media Modal -->
      @if (uploadModalOpen()) {
        <ll-modal labelledBy="media-upload-modal-title" size="xl" [busy]="uploading()" (dismissed)="closeUploadModal()">
          <form class="space-y-4" (submit)="submitUpload($event)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="media-upload-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="upload" [size]="18" class="text-[var(--color-primary)]" />
                {{ 'admin.mediaUploadBtn' | t }}
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="uploading()" (clicked)="closeUploadModal()">
                <ll-icon name="x" [size]="15" />
                {{ 'common.close' | t }}
              </ll-button>
            </div>

            @if (modalError(); as err) {
              <ll-alert tone="error" [message]="err" />
            }

            <label
              class="flex flex-col items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-[var(--color-border)] hover:border-[var(--color-primary)] bg-[var(--color-surface-canvas)] p-5 text-center transition-colors cursor-pointer"
            >
              @if (uploadPreviewUrl(); as preview) {
                <img [src]="preview" [alt]="selectedFile()?.name ?? ''" class="max-h-48 rounded-xl object-contain border border-[var(--color-border)]" />
              } @else {
                <span class="inline-flex h-11 w-11 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]">
                  <ll-icon name="upload" [size]="20" />
                </span>
              }
              @if (selectedFile(); as file) {
                <div class="text-sm font-bold text-[var(--color-text-primary)]">{{ file.name }}</div>
                <div class="text-xs text-[var(--color-text-secondary)]">{{ formatSize(file.size) }}</div>
              } @else {
                <div class="text-sm font-semibold text-[var(--color-text-primary)]">{{ 'studio.chooseFileBtn' | t }}</div>
              }
              <div class="text-xs text-[var(--color-text-muted)]">{{ 'admin.mediaAllowedFormatsHint' | t }}</div>
              <input
                type="file"
                class="sr-only"
                [accept]="mediaAccept"
                [disabled]="uploading()"
                (change)="onFileSelected($event)"
              />
            </label>

            <div class="grid gap-4 sm:grid-cols-2">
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
            </div>

            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="uploading()" (clicked)="closeUploadModal()">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="uploading()" [disabled]="!selectedFile()">
                <ll-icon name="upload" [size]="15" />
                {{ 'admin.mediaUploadBtn' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <!-- Edit Media Metadata Modal -->
      @if (editingAsset(); as asset) {
        <ll-modal labelledBy="media-edit-modal-title" size="xl" [busy]="pending.has(asset.id)" (dismissed)="closeEditModal()">
          <form class="space-y-4" (submit)="saveMetadata($event, asset)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="media-edit-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2 min-w-0">
                <ll-icon name="edit" [size]="18" class="text-[var(--color-primary)] shrink-0" />
                <span class="truncate">{{ 'common.edit' | t }} · {{ asset.fileName }}</span>
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="pending.has(asset.id)" (clicked)="closeEditModal()">
                <ll-icon name="x" [size]="15" />
                {{ 'common.close' | t }}
              </ll-button>
            </div>

            @if (modalError(); as err) {
              <ll-alert tone="error" [message]="err" />
            }

            <div class="flex items-center gap-4 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3">
              @if (asset.kind === 'Image') {
                <img
                  [src]="asset.publicUrl"
                  [alt]="asset.altText || asset.fileName"
                  class="h-20 w-32 rounded-lg object-cover shrink-0 border border-[var(--color-border)]"
                />
              } @else {
                <div class="h-16 w-20 rounded-lg bg-[var(--color-primary-soft)] text-[var(--color-primary)] flex items-center justify-center shrink-0">
                  <ll-icon [name]="asset.kind === 'Audio' ? 'activity' : 'file-text'" [size]="24" />
                </div>
              }
              <div class="min-w-0 space-y-1 text-xs">
                <div class="font-bold text-sm text-[var(--color-text-primary)] truncate">{{ asset.fileName }}</div>
                <div class="text-[var(--color-text-secondary)]">
                  {{ asset.kind }} · {{ formatSize(asset.sizeBytes) }} · {{ asset.mimeType }}
                </div>
                <div class="font-mono text-[11px] text-[var(--color-text-muted)] truncate">{{ asset.publicUrl }}</div>
              </div>
            </div>

            <div class="grid gap-4 sm:grid-cols-2">
              <ll-field [label]="'admin.mediaAltText' | t" fieldId="edit-media-alt">
                <ll-input
                  inputId="edit-media-alt"
                  [(value)]="editAltText"
                  [placeholder]="'admin.mediaAltPlaceholder' | t"
                />
              </ll-field>
              <ll-field [label]="'admin.courseTargetLanguage' | t" fieldId="edit-media-lang">
                <ll-select inputId="edit-media-lang" [options]="languageOptions()" [(value)]="editLanguage" />
              </ll-field>
            </div>

            <ll-field [label]="'controls.transcript' | t" fieldId="edit-media-transcript">
              <ll-textarea
                inputId="edit-media-transcript"
                [(value)]="editTranscript"
                [rows]="3"
                [placeholder]="'controls.transcript' | t"
              />
            </ll-field>

            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="pending.has(asset.id)" (clicked)="closeEditModal()">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="pending.has(asset.id)">
                {{ 'common.save' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <ll-confirm-dialog
        [open]="assetToDelete() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="assetToDelete() ? ('editor.deleteMedia' | t: { name: assetToDelete()!.fileName }) : ''"
        [confirmLabel]="'common.delete' | t"
        [cancelLabel]="'common.cancel' | t"
        [destructive]="true"
        [loading]="assetToDelete() !== null && pending.has(assetToDelete()!.id)"
        (confirmed)="confirmDeleteAsset()"
        (cancelled)="assetToDelete.set(null)"
      />
    </section>
  `,
})
export class AdminMediaLibraryPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly mediaApi = inject(MediaApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly search = signal('');
  protected readonly kindFilter = signal('all');
  protected readonly langFilter = signal('all');

  protected readonly uploadModalOpen = signal(false);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly uploadPreviewUrl = signal<string | null>(null);
  protected readonly uploadAltText = signal('');
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly uploadLanguage = linkedSignal<readonly UiSelectOption[], string>({
    source: () => this.languageOptions(),
    computation: (options, previous) =>
      options.find(option => option.value === previous?.value)?.value ?? options[0]?.value ?? '',
  });

  protected readonly editingAsset = signal<MediaAssetDto | null>(null);
  protected readonly editAltText = signal('');
  protected readonly editLanguage = signal('');
  protected readonly editTranscript = signal('');
  protected readonly assetToDelete = signal<MediaAssetDto | null>(null);
  protected readonly modalError = signal<string | null>(null);

  protected readonly pending = new PendingRows();
  protected readonly uploading = signal(false);
  protected readonly mediaAccept = mediaAccept;
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  constructor() {
    this.destroyRef.onDestroy(() => this.clearPreviewUrl());
  }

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

  protected readonly mediaResource = adminList(() => ({
    search: this.search().trim(), kind: this.kindFilter(), language: this.langFilter(),
  }), params => this.mediaApi.queryMedia(params));

  protected readonly assets = computed(() => this.mediaResource.result()?.items ?? []);

  protected openUploadModal(): void {
    this.clearPreviewUrl();
    this.selectedFile.set(null);
    this.uploadAltText.set('');
    this.modalError.set(null);
    this.uploadModalOpen.set(true);
  }

  protected closeUploadModal(): void {
    if (this.uploading()) return;
    this.clearPreviewUrl();
    this.selectedFile.set(null);
    this.modalError.set(null);
    this.uploadModalOpen.set(false);
  }

  protected onFileSelected(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0] ?? null;
    inputEl.value = '';
    this.modalError.set(null);
    this.clearPreviewUrl();
    if (!file) {
      this.selectedFile.set(null);
      return;
    }
    if (!validMedia(file)) {
      this.selectedFile.set(null);
      this.modalError.set(this.i18n.translate('editor.invalidMedia'));
      return;
    }
    this.selectedFile.set(file);
    if (file.type.startsWith('image/')) {
      this.uploadPreviewUrl.set(URL.createObjectURL(file));
    }
  }

  protected async submitUpload(event: Event): Promise<void> {
    event.preventDefault();
    const file = this.selectedFile();
    if (!file || this.uploading() || !this.validAlt(this.uploadAltText())) return;
    this.uploading.set(true);
    this.modalError.set(null);
    this.feedback.set(null);
    try {
      const formData = mediaPayload(file, this.uploadAltText(), this.uploadLanguage());
      const uploaded = await firstValueFrom(this.mediaApi.uploadMedia(formData));
      this.clearPreviewUrl();
      this.selectedFile.set(null);
      this.uploadAltText.set('');
      this.uploadModalOpen.set(false);
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.uploaded', { name: uploaded.fileName, status: uploaded.scanStatus }));
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.modalError.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.uploading.set(false);
    }
  }

  protected startEdit(asset: MediaAssetDto): void {
    this.modalError.set(null);
    this.editingAsset.set(asset);
    this.editAltText.set(asset.altText ?? '');
    this.editLanguage.set(asset.language ?? this.uploadLanguage());
    this.editTranscript.set(asset.transcriptText ?? '');
  }

  protected closeEditModal(): void {
    const current = this.editingAsset();
    if (current && this.pending.has(current.id)) return;
    this.editingAsset.set(null);
    this.modalError.set(null);
  }

  protected async saveMetadata(event: Event, asset: MediaAssetDto): Promise<void> {
    event.preventDefault();
    if (asset.id !== this.editingAsset()?.id || !this.validAlt(this.editAltText()) || !this.pending.start(asset.id)) return;
    this.modalError.set(null);
    try {
      await firstValueFrom(
        this.mediaApi.updateMediaMetadata(asset.id, {
          altText: this.editAltText().trim() || null,
          language: this.editLanguage() || asset.language,
          transcriptText: this.editTranscript().trim() || null,
          subtitlesVtt: asset.subtitlesVtt,
        }),
      );
      if (this.editingAsset()?.id === asset.id) this.editingAsset.set(null);
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.modalError.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(asset.id);
    }
  }

  protected async confirmDeleteAsset(): Promise<void> {
    const asset = this.assetToDelete();
    if (!asset || this.pending.has(asset.id)) return;
    this.pending.start(asset.id);
    try {
      await firstValueFrom(this.mediaApi.deleteMedia(asset.id));
      this.assetToDelete.set(null);
      this.feedbackTone.set('info');
      this.feedback.set(this.i18n.translate('notices.deleted', { name: asset.fileName }));
      this.mediaResource.reload();
    } catch (err: unknown) {
      this.assetToDelete.set(null);
      this.showError(err);
    } finally {
      this.pending.finish(asset.id);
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

  private validAlt(text: string): boolean {
    if (text.trim().length <= maxAltLength) return true;
    this.modalError.set(this.i18n.translate('editor.altLimit', { count: maxAltLength }));
    return false;
  }

  private clearPreviewUrl(): void {
    const current = this.uploadPreviewUrl();
    if (current) {
      URL.revokeObjectURL(current);
      this.uploadPreviewUrl.set(null);
    }
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
  }
}
