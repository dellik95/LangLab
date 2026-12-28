import { Component, computed, inject, input, output, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { NgOptimizedImage } from '@angular/common';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { resolveThemeImageUrl } from '../../../core/theme/theme-image.pipe';
import { ThemeService } from '../../../core/theme/theme.service';
import { UiAudioControls } from '../audio-controls/ui-audio-controls';
import { UiBadge } from '../badge/ui-badge';
import { UiIcon } from '../icon/ui-icon';
import { UiProgressRing } from '../progress-ring/ui-progress-ring';
import { UiRichText } from '../rich-text/ui-rich-text';

const HERO_IMAGES = [
  '/images/course-cover-spain.jpg',
  '/images/hero-spain.jpg',
  '/images/onboarding-arch.jpg',
] as const;

@Component({
  selector: 'll-handbook-header',
  imports: [TranslatePipe, NgOptimizedImage, UiAudioControls, UiBadge, UiIcon, UiProgressRing, UiRichText],
  host: { class: 'contents' },
  templateUrl: './handbook-header.html',
})
export class HandbookHeader extends HandbookPart {
  private readonly themeService = inject(ThemeService);
  readonly title = input.required<string>();
  readonly summary = input<string>('');
  readonly moduleTitle = input<string>('');
  readonly builderMode = input(false);
  protected readonly settingsOpen = signal(false);

  readonly togglePhonetics = output<void>();
  readonly titleChange = output<string>();
  readonly summaryChange = output<string>();
  readonly saveStatus = input.required<string>();

  protected readonly variant = computed(() => this.handbook().heroLayout?.variant ?? 'split');
  protected readonly completedActivities = computed(() => this.context().score.done);
  protected readonly totalActivities = computed(() => this.context().score.total);
  protected readonly progressPercent = computed(() => this.context().score.percent);
  protected readonly heroImage = computed(() => {
    const custom = this.handbook().heroImageUrl?.trim();
    if (custom) {
      return resolveThemeImageUrl(custom, this.themeService.isDark());
    }
    const id = this.lessonId();
    let hash = 0;
    for (let i = 0; i < id.length; i++) {
      hash = (hash * 31 + id.charCodeAt(i)) % HERO_IMAGES.length;
    }
    return resolveThemeImageUrl(
      HERO_IMAGES[Math.abs(hash) % HERO_IMAGES.length],
      this.themeService.isDark(),
    );
  });
}
