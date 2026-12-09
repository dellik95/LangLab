import { NgOptimizedImage } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../../core/theme/theme-image.pipe';
import { BrandLogo } from '../brand-logo/brand-logo';
import { UiIcon } from '../icon/ui-icon';

@Component({
  selector: 'll-auth-split-layout',
  imports: [BrandLogo, NgOptimizedImage, ThemeImagePipe, TranslatePipe, UiIcon],
  templateUrl: './auth-split-layout.html',
})
export class AuthSplitLayout {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
  readonly variant = input<'centered' | 'split'>('centered');
  readonly icon = input<'brand' | 'lock'>('brand');

  protected readonly scenicImage = computed(() =>
    this.variant() === 'split' ? '/images/auth-tower.jpg' : '/images/onboarding-arch.jpg',
  );
}
