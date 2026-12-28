import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiSelect,
  type UiSelectOption,
  UiStateBox,
} from '../../../shared/ui';
import { adminList, AdminPager } from '../admin-list';
import { PendingRows } from '../pending-rows';
import { MediaApiService, type MediaAssetDto } from './media-api.service';
import { MediaEditModal } from './media-edit-modal';
import { MediaUploadModal } from './media-upload-modal';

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
    UiIcon,
    UiInput,
    UiPageHeader,
    UiSelect,
    UiStateBox,
    MediaUploadModal,
    MediaEditModal,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.mediaTitle' | t"
        [subtitle]="'admin.mediaSubtitle' | t"
      >
        <ll-icon headerIcon name="image" [size]="22" />
        <div headerActions class="flex flex-wrap items-center gap-2">
          <ll-button variant="secondary" size="sm" (clicked)="mediaResource.reload()">
            <ll-icon name="refresh" [size]="14" />
            {{ 'common.refresh' | t }}
          </ll-button>
          <ll-button variant="primary" (clicked)="uploadModalOpen.set(true)">
            <ll-icon name="upload" [size]="16" />
            {{ 'admin.mediaUploadBtn' | t }}
          </ll-button>
        </div>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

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

      <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        @for (asset of assets(); track asset.id) {
          <ll-card>
            <div class="space-y-3">
              <div
                class="relative aspect-video rounded-xl overflow-hidden border border-[var(--color-border)] bg-[var(--color-surface-canvas)] flex items-center justify-center"
              >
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
                    <span class="block text-xs font-mono text-[var(--color-text-secondary)]">
                      {{ asset.mimeType }}
                    </span>
                  </div>
                }
              </div>

              <div class="space-y-1">
                <div class="flex items-center justify-between gap-2">
                  <span class="font-bold text-sm text-[var(--color-text-primary)] truncate">
                    {{ asset.fileName }}
                  </span>
                  <ll-badge tone="success">{{ scanStatusLabel(asset.scanStatus) }}</ll-badge>
                </div>
                <div class="text-xs text-[var(--color-text-secondary)]">
                  {{ kindLabel(asset.kind) }} · {{ formatSize(asset.sizeBytes) }} ·
                  {{ asset.createdAtUtc | date: 'shortDate' : undefined : formatLocale() }}
                </div>
                @if (asset.altText) {
                  <p class="text-xs text-[var(--color-text-secondary)] truncate">
                    Alt: {{ asset.altText }}
                  </p>
                }
              </div>

              <div
                class="flex flex-wrap items-center justify-between gap-1.5 pt-2 border-t border-[var(--color-border)]"
              >
                <div class="flex items-center gap-1.5">
                  <ll-button size="sm" variant="secondary" (clicked)="copyUrl(asset.publicUrl)">
                    <ll-icon name="copy" [size]="13" />
                    URL
                  </ll-button>
                  <ll-button size="sm" variant="secondary" (clicked)="editingAsset.set(asset)">
                    <ll-icon name="edit" [size]="13" />
                    {{ 'common.edit' | t }}
                  </ll-button>
                </div>
                <ll-button
                  size="sm"
                  variant="danger"
                  [ariaLabel]="'common.delete' | t"
                  [disabled]="pending.has(asset.id)"
                  (clicked)="assetToDelete.set(asset)"
                >
                  <ll-icon name="trash" [size]="13" />
                </ll-button>
              </div>
            </div>
          </ll-card>
        } @empty {
          @if (!mediaResource.loading()) {
            <div class="sm:col-span-2 lg:col-span-3">
              <ll-state-box kind="empty" [title]="'common.noResults' | t" />
            </div>
          }
        }
      </div>

      <ll-admin-pager
        [data]="mediaResource.result()"
        [loading]="mediaResource.loading()"
        [failed]="mediaResource.error()"
        (go)="mediaResource.page.set($event)"
        (retry)="mediaResource.reload()"
      />

      <ll-media-upload-modal
        [open]="uploadModalOpen()"
        [languageOptions]="languageOptions()"
        (uploaded)="onUploaded($event)"
        (closed)="uploadModalOpen.set(false)"
      />

      <ll-media-edit-modal
        [asset]="editingAsset()"
        [languageOptions]="languageOptions()"
        (saved)="onMetadataSaved()"
        (closed)="editingAsset.set(null)"
      />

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
  private readonly mediaApi = inject(MediaApiService);
  private readonly registry = inject(LanguageRegistryStore);

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly search = signal('');
  protected readonly kindFilter = signal('all');
  protected readonly langFilter = signal('all');
  protected readonly uploadModalOpen = signal(false);
  protected readonly editingAsset = signal<MediaAssetDto | null>(null);
  protected readonly assetToDelete = signal<MediaAssetDto | null>(null);
  protected readonly pending = new PendingRows();
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly kindFilterOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allKinds') },
    { value: 'Image', label: this.i18n.translate('admin.mediaKindImage') },
    { value: 'Audio', label: this.i18n.translate('admin.mediaKindAudio') },
    { value: 'Document', label: this.i18n.translate('admin.mediaKindDocument') },
  ]);

  protected readonly languageOptions = computed<readonly UiSelectOption[]>(() => {
    const targets = this.registry.languageOptions();
    const locales = this.registry
      .instructionLocales()
      .filter((value) => !targets.some((o) => o.value === value));
    return [
      ...targets,
      ...locales.map((value) => ({
        value,
        label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
      })),
    ];
  });

  protected readonly languageFilterOptions = computed(() => [
    { value: 'all', label: this.i18n.translate('controls.allLanguages') },
    ...this.languageOptions(),
  ]);

  protected readonly mediaResource = adminList(
    () => ({
      search: this.search().trim(),
      kind: this.kindFilter(),
      language: this.langFilter(),
    }),
    (params) => this.mediaApi.queryMedia(params),
  );

  protected readonly assets = computed(() => this.mediaResource.result()?.items ?? []);

  protected onUploaded(uploaded: MediaAssetDto): void {
    this.uploadModalOpen.set(false);
    this.feedbackTone.set('success');
    this.feedback.set(
      this.i18n.translate('notices.uploaded', {
        name: uploaded.fileName,
        status: uploaded.scanStatus,
      }),
    );
    this.mediaResource.reload();
  }

  protected onMetadataSaved(): void {
    this.editingAsset.set(null);
    this.feedbackTone.set('success');
    this.feedback.set(this.i18n.translate('admin.mediaSavedNotice'));
    this.mediaResource.reload();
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
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(asset.id);
    }
  }

  protected copyUrl(url: string): void {
    navigator.clipboard?.writeText(url);
    this.feedbackTone.set('info');
    this.feedback.set(this.i18n.translate('notices.copied', { url }));
  }

  protected kindLabel(kind: string): string {
    switch (kind) {
      case 'Image':
        return this.i18n.translate('admin.mediaKindImage');
      case 'Audio':
        return this.i18n.translate('admin.mediaKindAudio');
      case 'Document':
        return this.i18n.translate('admin.mediaKindDocument');
      default:
        return kind;
    }
  }

  protected scanStatusLabel(status: string): string {
    return status === 'Clean' ? this.i18n.translate('admin.mediaScanClean') : status;
  }

  protected formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }
}
