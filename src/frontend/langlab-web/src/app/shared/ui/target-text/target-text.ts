import { Component, computed, Directive, inject, input } from '@angular/core';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';

@Directive({
  selector: '[llTargetLang]',
  host: {
    '[attr.lang]': 'resolvedLang()',
    '[attr.dir]': 'resolvedDir()',
  },
})
export class TargetLangDirective {
  private readonly registry = inject(LanguageRegistryStore);
  readonly llTargetLang = input<string>(DEFAULT_LOCALES.defaultTarget);

  protected readonly resolvedLang = computed(() => this.registry.findByCode(this.llTargetLang()).code);
  protected readonly resolvedDir = computed(() => this.registry.findByCode(this.llTargetLang()).writingDirection);
}

@Component({
  selector: 'll-target-text',
  template: `
    <span [attr.lang]="resolvedLang()" [attr.dir]="resolvedDir()">
      <ng-content />
    </span>
  `,
})
export class TargetText {
  private readonly registry = inject(LanguageRegistryStore);
  readonly targetLanguage = input<string>(DEFAULT_LOCALES.defaultTarget);

  protected readonly resolvedLang = computed(() => this.registry.findByCode(this.targetLanguage()).code);
  protected readonly resolvedDir = computed(() => this.registry.findByCode(this.targetLanguage()).writingDirection);
}
