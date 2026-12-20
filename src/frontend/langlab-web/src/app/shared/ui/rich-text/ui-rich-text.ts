import { Component, computed, input } from '@angular/core';
import { sanitizeRichTextHtml } from './rich-text.utils';

@Component({
  selector: 'll-rich-text',
  host: { class: 'block' },
  template: `<div class="ll-rich-text" [class.ll-rich-text--inline]="inline()" [innerHTML]="html()"></div>`,
})
export class UiRichText {
  readonly content = input<string | null | undefined>('');
  readonly inline = input<boolean>(false);

  protected readonly html = computed(() => sanitizeRichTextHtml(this.content()));
}
