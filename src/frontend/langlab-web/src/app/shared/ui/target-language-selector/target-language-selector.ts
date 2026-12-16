import { Component, computed, inject, input, model } from '@angular/core';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';

@Component({
  selector: 'll-target-language-selector',
  template: `
    @if (registry.hasMultipleLanguages()) {
      <div class="space-y-1">
        <label [attr.for]="selectId()" class="block text-xs font-semibold text-[var(--color-text-secondary)]">
          {{ label() ?? i18n.translate('profile.activeLanguage') }}
        </label>
        <select
          [id]="selectId()"
          [disabled]="disabled()"
          [value]="selected()"
          (change)="onChange($event)"
          class="rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-sm text-[var(--color-text-primary)]"
        >
          @if (allLabel(); as all) { <option value="">{{ all }}</option> }
          @for (lang of options(); track lang.code) {
            <option [value]="lang.code" [selected]="lang.code === selected()">{{ lang.displayName }}</option>
          }
        </select>
      </div>
    }
  `,
})
export class TargetLanguageSelector {
  protected readonly registry = inject(LanguageRegistryStore);
  protected readonly i18n = inject(I18nStore);

  readonly selectId = input('target-language-select');
  readonly disabled = input(false);
  readonly label = input<string>();
  readonly allLabel = input<string>();
  readonly selected = model<string>('');

  protected readonly options = computed(() => {
    const locale = this.i18n.locale();
    return this.registry.languages().map((lang) => ({
      code: lang.code,
      displayName: lang.displayNames?.[locale] ?? lang.nativeName,
    }));
  });

  protected onChange(event: Event): void {
    this.selected.set((event.target as HTMLSelectElement).value);
  }
}
