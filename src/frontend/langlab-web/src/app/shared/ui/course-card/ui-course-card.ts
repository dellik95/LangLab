import { NgOptimizedImage } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { BadgeTone, UiBadge } from '../badge/ui-badge';
import { UiCard } from '../card/ui-card';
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
  imports: [NgOptimizedImage, RouterLink, TranslatePipe, UiBadge, UiCard, UiLink],
  templateUrl: './ui-course-card.html',
})
export class UiCourseCard {
  readonly course = input.required<CourseCardData>();
  readonly linkTo = input.required<string | readonly unknown[]>();
  readonly mode = input<'grid' | 'list'>('grid');
  readonly guestPreview = input(false);
  readonly priority = input(false);

  protected readonly levelTone = computed<BadgeTone>(() => {
    const code = this.course().levelCode;
    if (code === 'A1' || code === 'A2') return 'warm';
    if (code === 'B1' || code === 'B2') return 'primary';
    return 'success';
  });
}
