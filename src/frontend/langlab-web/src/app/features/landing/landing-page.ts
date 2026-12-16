import { LandingShowcase } from './landing-showcase';
import { I18nStore } from '../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { computed, inject, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { TargetText } from '../../shared/ui/target-text/target-text';
import { UiBadge, UiFeatureCard, UiIcon, UiLink } from '../../shared/ui';

@Component({
  selector: 'll-landing-page',
  imports: [NgOptimizedImage, RouterLink, TargetText, ThemeImagePipe, TranslatePipe, UiBadge, UiFeatureCard, UiIcon, UiLink, LandingShowcase],
  templateUrl: './landing-page.html',
})
export class LandingPage {
  private readonly i18n = inject(I18nStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  protected readonly duration = computed(() => {
    const minutes = this.languageStore.dailyMinutes();
    return minutes.length ? this.i18n.translate('seo.daily', { min: Math.min(...minutes), max: Math.max(...minutes) }) : '';
  });
  protected readonly cefrRoadmap = computed(() => this.languageStore.levels().map(code => ({
    code, description: this.i18n.levelDescription(code),
  })));
}
