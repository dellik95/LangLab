import { MediaAssetDto, MediaApiService } from '../../media/media-api.service';
import { Component, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiIcon, UiInput, UiModal } from '../../../../shared/ui';
import { rxResource } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { BlockEditorStore } from './block-editor.store';

@Component({
  selector: 'll-block-media',
  imports: [UiAlert, UiButton, UiIcon, UiInput, UiModal, UiBadge, TranslatePipe],
  templateUrl: './block-media.html',
})
export class BlockMedia {
  protected readonly store = inject(BlockEditorStore);
  private readonly mediaApi = inject(MediaApiService);
  protected readonly search = signal('');
  protected readonly media = rxResource({
    stream: () =>
      this.mediaApi.queryMedia({ page: 1, pageSize: 100 }).pipe(map((page) => page.items)),
  });

  protected readonly filteredMedia = computed(() => {
    const items = this.media.value() ?? [];
    const q = this.search().trim().toLowerCase();
    if (!q) return items;
    return items.filter(
      (a) =>
        a.fileName.toLowerCase().includes(q) ||
        (a.altText?.toLowerCase().includes(q) ?? false) ||
        a.kind.toLowerCase().includes(q),
    );
  });

  protected pickMediaAsset(asset: MediaAssetDto) {
    const id = this.store.mediaPickerTarget();
    if (!id) return;
    if (id === '__hero__') {
      this.store.edit((doc) => {
        doc.heroImageUrl = asset.publicUrl;
      });
    } else {
      this.store.editBlock(id, (block) => {
        block.media = {
          mediaKind: asset.kind === 'Audio' ? 'audio' : 'image',
          url: asset.publicUrl,
          caption: asset.altText || asset.fileName,
          altText: asset.altText || asset.fileName,
        };
      });
    }
    this.store.mediaPickerTarget.set(null);
  }
}
