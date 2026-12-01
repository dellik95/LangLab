import { NgOptimizedImage } from '@angular/common';
import { Component, input } from '@angular/core';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { BrandLogo } from '../brand-logo/brand-logo';
import { TargetText } from '../target-text/target-text';

@Component({
  selector: 'll-auth-split-layout',
  imports: [BrandLogo, NgOptimizedImage, TargetText, TranslatePipe],
  templateUrl: './auth-split-layout.html',
})
export class AuthSplitLayout {
  readonly title = input.required<string>();
  readonly subtitle = input<string | null>(null);
}
