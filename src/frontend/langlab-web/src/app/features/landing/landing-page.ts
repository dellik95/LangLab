import { I18nStore } from '../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { computed, inject, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { TargetText, UiBadge, UiFeatureCard, UiIcon, UiLink } from '../../shared/ui';

type ShowcaseTab = 'lesson' | 'catalog' | 'dashboard';

@Component({
  selector: 'll-landing-page',
  imports: [NgOptimizedImage, RouterLink, TargetText, ThemeImagePipe, TranslatePipe, UiBadge, UiFeatureCard, UiIcon, UiLink],
  templateUrl: './landing-page.html',
})
export class LandingPage {
  private readonly i18n = inject(I18nStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  protected readonly activeShowcase = signal<ShowcaseTab>('lesson');
  protected readonly cefrRoadmap = computed(() => this.languageStore.levels().map(code => ({
    code, description: this.i18n.levelDescription(code),
  })));
  protected readonly spanishChars = computed(() => this.languageStore.findByCode('es').specialChars);

  protected selectShowcase(tab: ShowcaseTab): void {
    this.activeShowcase.set(tab);
  }
}
