import { Component, computed, DestroyRef, inject, input, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom, map } from 'rxjs';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
} from '../../../../shared/ui';
import { MediaApiService, type MediaAssetDto } from '../../media/media-api.service';
import { imageAccept, maxAltLength, mediaAccept, mediaPayload, validMedia } from '../../media/media-upload';
import { BlockEditorStore } from './block-editor.store';

type MediaKindFilter = 'all' | 'Image' | 'Audio';

@Component({
  selector: 'll-block-media',
  imports: [UiAlert, UiBadge, UiButton, UiField, UiIcon, UiInput, UiModal, TranslatePipe],
  templateUrl: './block-media.html',
})
export class BlockMedia {
  protected readonly store = inject(BlockEditorStore);
  private readonly mediaApi = inject(MediaApiService);
  private readonly destroyRef = inject(DestroyRef);

  readonly targetLanguage = input<string>('');

  protected readonly maxAltLength = maxAltLength;

  protected readonly activeTab = linkedSignal<'library' | 'upload'>(
    () => this.store.mediaPickerTarget()?.tab ?? 'library',
  );
  protected readonly imageOnly = computed(() => this.store.mediaPickerTarget()?.imageOnly === true);
  protected readonly acceptTypes = computed(() => (this.imageOnly() ? imageAccept : mediaAccept));

  // Library state
  protected readonly search = signal('');
  protected readonly kindFilter = linkedSignal<MediaKindFilter>(() => (this.imageOnly() ? 'Image' : 'all'));
  protected readonly previewAssetId = signal<string | null>(null);

  protected readonly media = rxResource({
    stream: () =>
      this.mediaApi.queryMedia({ page: 1, pageSize: 100 }).pipe(map((page) => page.items)),
  });

  protected readonly filteredMedia = computed(() => {
    const items = this.media.value() ?? [];
    const kind = this.kindFilter();
    const q = this.search().trim().toLowerCase();
    return items.filter((a) => {
      if (this.imageOnly() && a.kind !== 'Image') return false;
      if (kind !== 'all' && a.kind !== kind) return false;
      if (!q) return true;
      return (
        a.fileName.toLowerCase().includes(q) ||
        (a.altText?.toLowerCase().includes(q) ?? false) ||
        a.kind.toLowerCase().includes(q)
      );
    });
  });

  protected readonly previewAsset = computed<MediaAssetDto | null>(() => {
    const items = this.filteredMedia();
    if (items.length === 0) return null;
    const selectedId = this.previewAssetId();
    return items.find((a) => a.id === selectedId) ?? items[0];
  });

  // Upload state
  protected readonly uploadFile = signal<File | null>(null);
  protected readonly uploadPreviewUrl = signal<string | null>(null);
  protected readonly uploadAltText = signal('');
  protected readonly uploading = signal(false);
  protected readonly uploadError = signal<string | null>(null);
  protected readonly dragOver = signal(false);

  protected readonly uploadIsImage = computed(() =>
    (this.uploadFile()?.type ?? '').startsWith('image/'),
  );
  protected readonly uploadIsAudio = computed(() =>
    (this.uploadFile()?.type ?? '').startsWith('audio/'),
  );

  constructor() {
    this.destroyRef.onDestroy(() => this.revokeLocalPreview());
  }

  protected selectPreview(asset: MediaAssetDto): void {
    this.previewAssetId.set(asset.id);
  }

  protected pickMediaAsset(asset: MediaAssetDto): void {
    const req = this.store.mediaPickerTarget();
    if (!req) return;
    if (req.target === '__hero__') {
      this.store.edit((doc) => {
        doc.heroImageUrl = asset.publicUrl;
      });
    } else {
      this.store.editBlock(req.target, (block) => {
        if (block.kind === 'listening') {
          block.listening ??= { audioUrl: '', transcript: '', translation: '', questions: [] };
          block.listening.audioUrl = asset.publicUrl;
          return;
        }
        block.media = {
          mediaKind: asset.kind === 'Audio' ? 'audio' : 'image',
          url: asset.publicUrl,
          caption: asset.altText || asset.fileName,
          altText: asset.altText || asset.fileName,
        };
      });
    }
    this.close();
  }

  protected onFileChosen(event: Event): void {
    const inputEl = event.target as HTMLInputElement;
    const file = inputEl.files?.[0] ?? null;
    if (file) this.stageFile(file);
    inputEl.value = '';
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(true);
  }

  protected onDragLeave(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
  }

  protected onDropFile(event: DragEvent): void {
    event.preventDefault();
    this.dragOver.set(false);
    const file = event.dataTransfer?.files?.[0] ?? null;
    if (file) this.stageFile(file);
  }

  protected clearStagedFile(): void {
    this.revokeLocalPreview();
    this.uploadFile.set(null);
    this.uploadError.set(null);
  }

  protected async submitUpload(): Promise<void> {
    const file = this.uploadFile();
    if (!file || this.uploading()) return;
    this.uploading.set(true);
    this.uploadError.set(null);
    try {
      const form = mediaPayload(file, this.uploadAltText().slice(0, maxAltLength), this.targetLanguage());
      const uploaded = await firstValueFrom(this.mediaApi.uploadMedia(form));
      this.media.reload();
      this.pickMediaAsset(uploaded);
    } catch {
      this.uploadError.set('common.errorGeneric');
    } finally {
      this.uploading.set(false);
    }
  }

  protected formatBytes(bytes: number): string {
    if (!bytes || bytes < 1024) return `${bytes || 0} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }

  protected close(): void {
    this.revokeLocalPreview();
    this.store.mediaPickerTarget.set(null);
  }

  private stageFile(file: File): void {
    this.uploadError.set(null);
    if (!validMedia(file, this.imageOnly())) {
      this.uploadError.set('builder.mediaInvalidFile');
      return;
    }
    this.revokeLocalPreview();
    this.uploadFile.set(file);
    this.uploadPreviewUrl.set(URL.createObjectURL(file));
    if (!this.uploadAltText().trim()) {
      this.uploadAltText.set(file.name.replace(/\.[^.]+$/, ''));
    }
  }

  private revokeLocalPreview(): void {
    const current = this.uploadPreviewUrl();
    if (current) {
      URL.revokeObjectURL(current);
      this.uploadPreviewUrl.set(null);
    }
  }
}
