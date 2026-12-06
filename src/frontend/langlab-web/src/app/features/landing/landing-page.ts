import { NgOptimizedImage } from '@angular/common';
import { Component, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { TargetText, UiBadge, UiFeatureCard, UiIcon, UiLink } from '../../shared/ui';

type ShowcaseTab = 'lesson' | 'catalog' | 'dashboard';

interface CefrRoadmapItem {
  readonly code: string;
  readonly descriptionKey: string;
}

const CEFR_ROADMAP: readonly CefrRoadmapItem[] = [
  { code: 'A1', descriptionKey: 'landing.levelA1' },
  { code: 'A2', descriptionKey: 'landing.levelA2' },
  { code: 'B1', descriptionKey: 'landing.levelB1' },
  { code: 'B2', descriptionKey: 'landing.levelB2' },
  { code: 'C1', descriptionKey: 'landing.levelC1' },
  { code: 'C2', descriptionKey: 'landing.levelC2' },
];

@Component({
  selector: 'll-landing-page',
  imports: [NgOptimizedImage, RouterLink, TargetText, ThemeImagePipe, TranslatePipe, UiBadge, UiFeatureCard, UiIcon, UiLink],
  templateUrl: './landing-page.html',
})
export class LandingPage {
  protected readonly activeShowcase = signal<ShowcaseTab>('lesson');
  protected readonly cefrRoadmap = CEFR_ROADMAP;
  protected readonly spanishChars = ['ñ', 'á', 'é', 'í', 'ó', 'ú', 'ü', '¿', '¡'] as const;

  protected selectShowcase(tab: ShowcaseTab): void {
    this.activeShowcase.set(tab);
  }
}
