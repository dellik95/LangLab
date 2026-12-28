import { Component, input, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert } from '../alert/ui-alert';
import { UiIcon } from '../icon/ui-icon';
import { type ScreenshotItem, UiScreenshotGallery } from './ui-screenshot-gallery';

const ALLOWED_TYPES = new Set(['image/png', 'image/jpeg', 'image/webp', 'image/gif']);
const MAX_SIZE_BYTES = 5 * 1024 * 1024;

@Component({
  selector: 'll-screenshot-uploader',
  imports: [TranslatePipe, UiAlert, UiIcon, UiScreenshotGallery],
  template: `
    <div class="space-y-2.5">
      <div class="flex flex-wrap items-center justify-between gap-2">
        <span class="text-xs font-bold text-[var(--color-text-secondary)] flex items-center gap-1.5">
          <ll-icon name="image" [size]="14" class="text-[var(--color-primary)]" />
          {{ 'richText.screenshotsLabel' | t }}
          <span class="font-normal text-[var(--color-text-muted)]">
            ({{ items().length }}/{{ maxFiles() }})
          </span>
        </span>
        @if (items().length < maxFiles()) {
          <label
            class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-1.5 text-xs font-semibold text-[var(--color-text-primary)] hover:border-[var(--color-primary)] hover:text-[var(--color-primary)] transition-colors cursor-pointer"
            [class.opacity-50]="uploading() || disabled()"
            [class.pointer-events-none]="uploading() || disabled()"
          >
            <ll-icon [name]="uploading() ? 'refresh' : 'upload'" [size]="13" [class.animate-spin]="uploading()" />
            <span>{{ (uploading() ? 'richText.uploadingScreenshot' : 'richText.addScreenshotBtn') | t }}</span>
            <input
              type="file"
              class="sr-only"
              accept="image/png,image/jpeg,image/webp,image/gif"
              [multiple]="true"
              [disabled]="uploading() || disabled()"
              (change)="onFilesSelected($event)"
            />
          </label>
        }
      </div>

      @if (validationError(); as errKey) {
        <ll-alert tone="error" [message]="errKey | t" />
      }

      @if (items().length < maxFiles()) {
        <div
          class="rounded-xl border border-dashed px-3 py-2.5 text-center text-xs transition-colors"
          [class]="
            dragging()
              ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/50 text-[var(--color-primary-on-soft)]'
              : 'border-[var(--color-border-strong)] bg-[var(--color-surface-canvas)]/50 text-[var(--color-text-muted)]'
          "
          (dragover)="onDragOver($event)"
          (dragleave)="dragging.set(false)"
          (drop)="onDrop($event)"
        >
          {{ 'richText.dropScreenshotHint' | t }}
        </div>
      }

      <ll-screenshot-gallery
        [items]="items()"
        [removable]="!disabled()"
        (removed)="removed.emit($event)"
      />
    </div>
  `,
})
export class UiScreenshotUploader {
  readonly items = input<readonly ScreenshotItem[]>([]);
  readonly maxFiles = input(4);
  readonly uploading = input(false);
  readonly disabled = input(false);

  readonly filesPicked = output<readonly File[]>();
  readonly removed = output<string>();

  protected readonly dragging = signal(false);
  protected readonly validationError = signal<string | null>(null);

  protected onFilesSelected(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    const files = inputEl.files ? Array.from(inputEl.files) : [];
    inputEl.value = '';
    this.emitValidated(files);
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    if (!this.disabled() && !this.uploading()) {
      this.dragging.set(true);
    }
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    if (this.disabled() || this.uploading()) return;
    const files = event.dataTransfer?.files ? Array.from(event.dataTransfer.files) : [];
    this.emitValidated(files);
  }

  validateAndEmit(files: readonly File[]): void {
    this.emitValidated(files);
  }

  private emitValidated(files: readonly File[]): void {
    this.validationError.set(null);
    if (files.length === 0) return;

    const remaining = this.maxFiles() - this.items().length;
    if (remaining <= 0) {
      this.validationError.set('richText.screenshotLimitError');
      return;
    }

    const valid: File[] = [];
    for (const file of files.slice(0, remaining)) {
      if (!ALLOWED_TYPES.has(file.type)) {
        this.validationError.set('richText.screenshotTypeError');
        continue;
      }
      if (file.size > MAX_SIZE_BYTES) {
        this.validationError.set('richText.screenshotSizeError');
        continue;
      }
      valid.push(file);
    }

    if (valid.length > 0) {
      this.filesPicked.emit(valid);
    }
  }
}
