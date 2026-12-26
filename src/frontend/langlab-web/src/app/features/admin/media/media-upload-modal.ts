import { Component, DestroyRef, inject, input, linkedSignal, output, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiSelect,
  type UiSelectOption,
} from '../../../shared/ui';
import { MediaApiService, type MediaAssetDto } from './media-api.service';
import { maxAltLength, mediaAccept, mediaPayload, validMedia } from './media-upload';

@Component({
  selector: 'll-media-upload-modal',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiSelect,
  ],
  template: `
    @if (open()) {
      <ll-modal labelledBy="media-upload-modal-title" size="xl" [busy]="uploading()" (dismissed)="close()">
        <form class="space-y-4" (submit)="submit($event)" novalidate>
          <div class="flex items-center justify-between gap-2">
            <h2
              id="media-upload-modal-title"
              class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2"
            >
              <ll-icon name="upload" [size]="18" class="text-[var(--color-primary)]" />
              {{ 'admin.mediaUploadBtn' | t }}
            </h2>
            <ll-button variant="ghost" size="sm" [disabled]="uploading()" (clicked)="close()">
              <ll-icon name="x" [size]="15" />
              {{ 'common.close' | t }}
            </ll-button>
          </div>

          @if (error(); as err) {
            <ll-alert tone="error" [message]="err" />
          }

          <label
            class="flex flex-col items-center justify-center gap-2 rounded-2xl border-2 border-dashed border-[var(--color-border)] hover:border-[var(--color-primary)] bg-[var(--color-surface-canvas)] p-5 text-center transition-colors cursor-pointer"
          >
            @if (previewUrl(); as preview) {
              <img
                [src]="preview"
                [alt]="selectedFile()?.name ?? ''"
                class="max-h-48 rounded-xl object-contain border border-[var(--color-border)]"
              />
            } @else {
              <span
                class="inline-flex h-11 w-11 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]"
              >
                <ll-icon name="upload" [size]="20" />
              </span>
            }
            @if (selectedFile(); as file) {
              <div class="text-sm font-bold text-[var(--color-text-primary)]">{{ file.name }}</div>
              <div class="text-xs text-[var(--color-text-secondary)]">{{ formatSize(file.size) }}</div>
            } @else {
              <div class="text-sm font-semibold text-[var(--color-text-primary)]">
                {{ 'studio.chooseFileBtn' | t }}
              </div>
            }
            <div class="text-xs text-[var(--color-text-muted)]">
              {{ 'admin.mediaAllowedFormatsHint' | t }}
            </div>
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
                [(value)]="altText"
                [placeholder]="'admin.mediaAltPlaceholder' | t"
              />
            </ll-field>
            <ll-field [label]="'admin.courseTargetLanguage' | t" fieldId="upload-lang">
              <ll-select inputId="upload-lang" [options]="languageOptions()" [(value)]="language" />
            </ll-field>
          </div>

          <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="uploading()" (clicked)="close()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button
              type="submit"
              variant="primary"
              [loading]="uploading()"
              [disabled]="!selectedFile()"
            >
              <ll-icon name="upload" [size]="15" />
              {{ 'admin.mediaUploadBtn' | t }}
            </ll-button>
          </div>
        </form>
      </ll-modal>
    }
  `,
})
export class MediaUploadModal {
  private readonly i18n = inject(I18nStore);
  private readonly mediaApi = inject(MediaApiService);
  private readonly destroyRef = inject(DestroyRef);

  readonly open = input(false);
  readonly languageOptions = input<readonly UiSelectOption[]>([]);

  readonly uploaded = output<MediaAssetDto>();
  readonly closed = output<void>();

  protected readonly mediaAccept = mediaAccept;
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly previewUrl = signal<string | null>(null);
  protected readonly altText = signal('');
  protected readonly language = linkedSignal<readonly UiSelectOption[], string>({
    source: () => this.languageOptions(),
    computation: (options, previous) =>
      options.find((o) => o.value === previous?.value)?.value ?? options[0]?.value ?? '',
  });
  protected readonly uploading = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.destroyRef.onDestroy(() => this.clearPreviewUrl());
  }

  protected onFileSelected(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0] ?? null;
    inputEl.value = '';
    this.error.set(null);
    this.clearPreviewUrl();
    if (!file) {
      this.selectedFile.set(null);
      return;
    }
    if (!validMedia(file)) {
      this.selectedFile.set(null);
      this.error.set(this.i18n.translate('editor.invalidMedia'));
      return;
    }
    this.selectedFile.set(file);
    if (file.type.startsWith('image/')) {
      this.previewUrl.set(URL.createObjectURL(file));
    }
  }

  protected async submit(event: Event): Promise<void> {
    event.preventDefault();
    const file = this.selectedFile();
    if (!file || this.uploading()) return;
    if (this.altText().trim().length > maxAltLength) {
      this.error.set(this.i18n.translate('editor.altLimit', { count: maxAltLength }));
      return;
    }
    this.uploading.set(true);
    this.error.set(null);
    try {
      const formData = mediaPayload(file, this.altText(), this.language());
      const asset = await firstValueFrom(this.mediaApi.uploadMedia(formData));
      this.resetState();
      this.uploaded.emit(asset);
    } catch (err: unknown) {
      this.error.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.uploading.set(false);
    }
  }

  protected close(): void {
    if (this.uploading()) return;
    this.resetState();
    this.closed.emit();
  }

  protected formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }

  private resetState(): void {
    this.clearPreviewUrl();
    this.selectedFile.set(null);
    this.altText.set('');
    this.error.set(null);
  }

  private clearPreviewUrl(): void {
    const current = this.previewUrl();
    if (current) {
      URL.revokeObjectURL(current);
      this.previewUrl.set(null);
    }
  }
}
