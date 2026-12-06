import { NgOptimizedImage } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../../core/theme/theme-image.pipe';
import { BadgeTone, UiBadge } from '../badge/ui-badge';
import { UiCard } from '../card/ui-card';
import { UiIcon } from '../icon/ui-icon';
import { UiLink } from '../link/ui-link';

export interface CourseCardData {
  readonly id: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly levelCode: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly coverUrl: string | null;
  readonly moduleCount: number;
  readonly lessonCount: number;
}

@Component({
  selector: 'll-course-card',
  imports: [NgOptimizedImage, RouterLink, ThemeImagePipe, TranslatePipe, UiBadge, UiCard, UiIcon, UiLink],
  templateUrl: './ui-course-card.html',
})
export class UiCourseCard {
  readonly course = input.required<CourseCardData>();
  readonly linkTo = input.required<string | readonly unknown[]>();
  readonly ctaLinkTo = input<string | readonly unknown[] | null>(null);
  readonly ctaLabel = input<string | null>(null);
  readonly mode = input<'grid' | 'list'>('grid');
  readonly guestPreview = input(false);
  readonly priority = input(false);
  readonly isOfflineAvailable = input(false);

  protected readonly resolvedCtaLink = computed(() => this.ctaLinkTo() ?? this.linkTo());

  protected readonly estimatedHours = computed(() =>
    Math.max(1, Math.round((this.course().lessonCount * 20) / 60)),
  );

  protected readonly levelTone = computed<BadgeTone>(() => {
    switch (this.course().levelCode.toUpperCase()) {
      case 'A1':
        return 'success';
      case 'A2':
        return 'warm';
      case 'B1':
        return 'sky';
      case 'B2':
        return 'rose';
      default:
        return 'primary';
    }
  });
}
