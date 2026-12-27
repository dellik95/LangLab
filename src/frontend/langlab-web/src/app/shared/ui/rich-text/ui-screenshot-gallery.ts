import { Component, input, output, signal } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import { UiModal } from '../confirm-dialog/ui-modal';

export interface ScreenshotItem {
  readonly mediaId: string;
  readonly url: string;
  readonly fileName: string;
  readonly sizeBytes: number;
}

@Component({
  selector: 'll-screenshot-gallery',
  imports: [TranslatePipe, UiButton, UiIcon, UiModal],
  template: `
    @if (items().length > 0) {
      <div class="flex flex-wrap gap-2.5">
        @for (item of items(); track item.mediaId) {
          <div
            class="group relative w-28 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] overflow-hidden shadow-xs"
          >
            <button
              type="button"
              class="block w-full aspect-video overflow-hidden cursor-zoom-in focus:outline-none focus:ring-2 focus:ring-[var(--color-primary)]"
              [attr.aria-label]="('richText.openScreenshot' | t) + ': ' + item.fileName"
              (click)="previewing.set(item)"
            >
              <img
                [src]="item.url"
                [alt]="item.fileName"
                class="h-full w-full object-cover group-hover:scale-105 transition-transform"
              />
            </button>
            <div class="px-2 py-1 text-[10px] text-[var(--color-text-secondary)] truncate" [title]="item.fileName">
              {{ item.fileName }}
            </div>
            @if (removable()) {
              <button
                type="button"
                class="absolute top-1 right-1 inline-flex h-5 w-5 items-center justify-center rounded-full bg-slate-950/70 text-white hover:bg-[var(--color-danger)] transition-colors cursor-pointer"
                [attr.aria-label]="'common.delete' | t"
                (click)="removed.emit(item.mediaId)"
              >
                <ll-icon name="x" [size]="11" />
              </button>
            }
          </div>
        }
      </div>
    }

    @if (previewing(); as active) {
      <ll-modal labelledBy="screenshot-lightbox-title" size="2xl" (dismissed)="previewing.set(null)">
        <div class="space-y-3">
          <div class="flex items-center justify-between gap-2">
            <h3 id="screenshot-lightbox-title" class="text-sm font-extrabold text-[var(--color-text-primary)] truncate">
              {{ active.fileName }}
            </h3>
            <div class="flex items-center gap-2 shrink-0">
              <a
                [href]="active.url"
                target="_blank"
                rel="noopener noreferrer"
                class="inline-flex items-center gap-1 rounded-lg border border-[var(--color-border)] px-2.5 py-1 text-xs font-semibold text-[var(--color-text-secondary)] hover:border-[var(--color-primary)] hover:text-[var(--color-primary)]"
              >
                <ll-icon name="external-link" [size]="13" />
                {{ 'richText.openOriginal' | t }}
              </a>
              <ll-button variant="ghost" size="sm" (clicked)="previewing.set(null)">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>
          </div>
          <div class="max-h-[70vh] overflow-auto rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] flex items-center justify-center p-2">
            <img [src]="active.url" [alt]="active.fileName" class="max-h-[66vh] w-auto rounded-lg object-contain" />
          </div>
        </div>
      </ll-modal>
    }
  `,
})
export class UiScreenshotGallery {
  readonly items = input<readonly ScreenshotItem[]>([]);
  readonly removable = input(false);
  readonly removed = output<string>();

  protected readonly previewing = signal<ScreenshotItem | null>(null);
}
