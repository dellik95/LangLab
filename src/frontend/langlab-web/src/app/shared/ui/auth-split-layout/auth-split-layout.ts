import { NgOptimizedImage } from '@angular/common';
import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { BrandLogo } from '../brand-logo/brand-logo';

@Component({
  selector: 'll-auth-split-layout',
  imports: [BrandLogo, NgOptimizedImage, TranslatePipe],
  templateUrl: './auth-split-layout.html',
})
export class AuthSplitLayout {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
  readonly variant = input<'centered' | 'split'>('centered');
  readonly icon = input<'brand' | 'lock'>('brand');
}
