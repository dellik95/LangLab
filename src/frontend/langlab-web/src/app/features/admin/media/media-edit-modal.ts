import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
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
  UiTextarea,
} from '../../../shared/ui';
import { MediaApiService, type MediaAssetDto } from './media-api.service';
import { maxAltLength } from './media-upload';

@Component({
  selector: 'll-media-edit-modal',
  imports: [
    TranslatePipe,
    UiAlert,
    UiButton,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiSelect,
    UiTextarea,
  ],
  template: `
    @if (asset(); as current) {
      <ll-modal labelledBy="media-edit-modal-title" size="xl" [busy]="saving()" (dismissed)="close()">
        <form class="space-y-4" (submit)="save($event, current)" novalidate>
          <div class="flex items-center justify-between gap-2">
            <h2
              id="media-edit-modal-title"
              class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2 min-w-0"
            >
              <ll-icon name="edit" [size]="18" class="text-[var(--color-primary)] shrink-0" />
              <span class="truncate">{{ 'common.edit' | t }} · {{ current.fileName }}</span>
            </h2>
            <ll-button variant="ghost" size="sm" [disabled]="saving()" (clicked)="close()">
              <ll-icon name="x" [size]="15" />
              {{ 'common.close' | t }}
            </ll-button>
          </div>

          @if (error(); as err) {
            <ll-alert tone="error" [message]="err" />
          }

          <div
            class="flex items-center gap-4 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3"
          >
            @if (current.kind === 'Image') {
              <img
                [src]="current.publicUrl"
                [alt]="current.altText || current.fileName"
                class="h-20 w-32 rounded-lg object-cover shrink-0 border border-[var(--color-border)]"
              />
            } @else {
              <div
                class="h-16 w-20 rounded-lg bg-[var(--color-primary-soft)] text-[var(--color-primary)] flex items-center justify-center shrink-0"
              >
                <ll-icon [name]="current.kind === 'Audio' ? 'activity' : 'file-text'" [size]="24" />
              </div>
            }
            <div class="min-w-0 space-y-1 text-xs">
              <div class="font-bold text-sm text-[var(--color-text-primary)] truncate">
                {{ current.fileName }}
              </div>
              <div class="text-[var(--color-text-secondary)]">
                {{ current.kind }} · {{ formatSize(current.sizeBytes) }} · {{ current.mimeType }}
              </div>
              <div class="font-mono text-[11px] text-[var(--color-text-muted)] truncate">
                {{ current.publicUrl }}
              </div>
            </div>
          </div>

          <div class="grid gap-4 sm:grid-cols-2">
            <ll-field [label]="'admin.mediaAltText' | t" fieldId="edit-media-alt">
              <ll-input
                inputId="edit-media-alt"
                [(value)]="altText"
                [placeholder]="'admin.mediaAltPlaceholder' | t"
              />
            </ll-field>
            <ll-field [label]="'admin.courseTargetLanguage' | t" fieldId="edit-media-lang">
              <ll-select inputId="edit-media-lang" [options]="languageOptions()" [(value)]="language" />
            </ll-field>
          </div>

          <ll-field [label]="'controls.transcript' | t" fieldId="edit-media-transcript">
            <ll-textarea
              inputId="edit-media-transcript"
              [(value)]="transcript"
              [rows]="3"
              [placeholder]="'controls.transcript' | t"
            />
          </ll-field>

          <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="saving()" (clicked)="close()">
              {{ 'common.cancel' | t }}
            </ll-button>
            <ll-button type="submit" variant="primary" [loading]="saving()">
              {{ 'common.save' | t }}
            </ll-button>
          </div>
        </form>
      </ll-modal>
    }
  `,
})
export class MediaEditModal {
  private readonly i18n = inject(I18nStore);
  private readonly mediaApi = inject(MediaApiService);

  readonly asset = input<MediaAssetDto | null>(null);
  readonly languageOptions = input<readonly UiSelectOption[]>([]);

  readonly saved = output<void>();
  readonly closed = output<void>();

  protected readonly altText = linkedSignal(() => this.asset()?.altText ?? '');
  protected readonly language = linkedSignal(
    () => this.asset()?.language ?? this.languageOptions()[0]?.value ?? '',
  );
  protected readonly transcript = linkedSignal(() => this.asset()?.transcriptText ?? '');
  protected readonly saving = signal(false);
  protected readonly error = linkedSignal({
    source: this.asset,
    computation: (): string | null => null,
  });

  protected async save(event: Event, asset: MediaAssetDto): Promise<void> {
    event.preventDefault();
    if (this.saving()) return;
    if (this.altText().trim().length > maxAltLength) {
      this.error.set(this.i18n.translate('editor.altLimit', { count: maxAltLength }));
      return;
    }
    this.saving.set(true);
    this.error.set(null);
    try {
      await firstValueFrom(
        this.mediaApi.updateMediaMetadata(asset.id, {
          altText: this.altText().trim() || null,
          language: this.language() || asset.language,
          transcriptText: this.transcript().trim() || null,
          subtitlesVtt: asset.subtitlesVtt,
        }),
      );
      this.saved.emit();
    } catch (err: unknown) {
      this.error.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.saving.set(false);
    }
  }

  protected close(): void {
    if (this.saving()) return;
    this.closed.emit();
  }

  protected formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
  }
}
