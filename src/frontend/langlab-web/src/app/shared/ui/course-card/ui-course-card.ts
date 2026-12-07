import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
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
  readonly program?: string | null;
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
  private readonly router = inject(Router);

  readonly course = input.required<CourseCardData>();
  readonly linkTo = input.required<string | readonly unknown[]>();
  readonly ctaLinkTo = input<string | readonly unknown[] | null>(null);
  readonly ctaLabel = input<string | null>(null);
  readonly progressPercent = input<number | null>(null);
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

  protected onCardClick(event: MouseEvent): void {
    const target = event.target as HTMLElement | null;
    if (target?.closest('a, button')) {
      return;
    }
    const dest = this.linkTo();
    if (typeof dest === 'string') {
      void this.router.navigateByUrl(dest);
    } else {
      void this.router.navigate([...dest]);
    }
  }
}
