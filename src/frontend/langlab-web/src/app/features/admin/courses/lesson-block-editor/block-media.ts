import { MediaAssetDto, MediaApiService } from '../../media/media-api.service';
import { Component, inject } from '@angular/core';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../../shared/ui';
import { rxResource } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { BlockEditorStore } from './block-editor.store';

@Component({
  selector: 'll-block-media',
  imports: [UiAlert, UiButton, UiCard, UiIcon, UiBadge, TranslatePipe],
  templateUrl: './block-media.html',
})
export class BlockMedia {
  protected readonly store = inject(BlockEditorStore);
  private readonly mediaApi = inject(MediaApiService);
  protected readonly media = rxResource({
    stream: () =>
      this.mediaApi.queryMedia({ page: 1, pageSize: 30 }).pipe(map((page) => page.items)),
  });

  protected pickMediaAsset(asset: MediaAssetDto) {
    const id = this.store.mediaPickerTarget();
    if (!id) return;
    this.store.editBlock(id, (block) => {
      block.media = {
        mediaKind: asset.kind === 'Audio' ? 'audio' : 'image',
        url: asset.publicUrl,
        caption: asset.altText || asset.fileName,
        altText: asset.altText || asset.fileName,
      };
    });
    this.store.mediaPickerTarget.set(null);
  }
}
