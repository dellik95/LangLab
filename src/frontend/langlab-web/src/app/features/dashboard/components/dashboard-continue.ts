import { Component, computed, inject } from '@angular/core';
import { StudentProgressStore } from '../../../core/progress/student-progress.store';
import { RouterLink } from '@angular/router';
import { NgOptimizedImage } from '@angular/common';
import { ThemeImagePipe } from '../../../core/theme/theme-image.pipe';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiLink, UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-dashboard-continue',
  imports: [TranslatePipe, NgOptimizedImage, RouterLink, ThemeImagePipe, UiLink, UiIcon],
  host: { class: 'contents' },
  templateUrl: './dashboard-continue.html',
})
export class DashboardContinue {
  protected readonly progressStore = inject(StudentProgressStore);
  protected readonly continueRoute = computed<readonly string[]>(() => {
    const rec = this.progressStore.continueLearning();
    return rec ? ['/app/lessons', rec.lessonId] : ['/app/courses'];
  });

}
