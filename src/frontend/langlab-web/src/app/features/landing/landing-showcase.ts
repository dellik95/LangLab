import { I18nStore } from '../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { computed, inject, Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { TargetText } from '../../shared/ui/target-text/target-text';
import { UiBadge, UiTabs } from '../../shared/ui';

@Component({
  selector: 'll-landing-showcase',
  imports: [NgOptimizedImage, RouterLink, TargetText, ThemeImagePipe, TranslatePipe, UiBadge, UiTabs],
  templateUrl: './landing-showcase.html',
})
export class LandingShowcase {
  private readonly i18n = inject(I18nStore);
  private readonly languageStore = inject(LanguageRegistryStore);
  protected readonly activeShowcase = signal<string>('lesson');
  protected readonly spanishChars = computed(() => this.languageStore.findByCode('es').specialChars);

  protected readonly showcaseTabs = computed(() => [
    { id: 'lesson', label: this.i18n.translate('landing.showcaseTabLesson') },
    { id: 'catalog', label: this.i18n.translate('landing.showcaseTabCatalog') },
    { id: 'dashboard', label: this.i18n.translate('landing.showcaseTabDashboard') },
  ]);
}
