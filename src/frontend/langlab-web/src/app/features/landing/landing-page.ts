import { NgOptimizedImage } from '@angular/common';
import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { TargetText, UiBadge, UiCard } from '../../shared/ui';

@Component({
  selector: 'll-landing-page',
  imports: [NgOptimizedImage, RouterLink, TargetText, TranslatePipe, UiBadge, UiCard],
  templateUrl: './landing-page.html',
})
export class LandingPage {}
