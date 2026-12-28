import { Component, computed, inject, input, model, output, signal } from '@angular/core';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-tutor-composer',
  imports: [TranslatePipe, UiIcon],
  host: { class: 'contents' },
  templateUrl: './tutor-composer.html',
})
export class TutorComposer {
  readonly draftText = model.required<string>();
  readonly language = input.required<string>();
  readonly sending = input(false);
  readonly loading = input(false);
  readonly disabled = input(false);
  readonly stop = output<void>();
  readonly send = output<void>();
  private readonly registry = inject(LanguageRegistryStore);
  protected readonly profile = computed(() => this.registry.findByCode(this.language()));
  protected readonly showDiacritics = signal(false);

  protected appendSpecialChar(ch: string) {
    this.draftText.update(value => value + ch);
  }

  protected onKeyDown(event: KeyboardEvent) {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing || event.repeat) return;
    event.preventDefault();
    if (!this.sending() && !this.loading() && !this.disabled()) this.send.emit();
  }
}
