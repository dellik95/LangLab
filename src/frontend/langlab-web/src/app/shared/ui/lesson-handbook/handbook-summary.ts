import { Component, computed, input } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiBadge } from '../badge/ui-badge';
import { UiButton } from '../button/ui-button';
import { UiIcon } from '../icon/ui-icon';
import { UiLink } from '../link/ui-link';
import { UiProgressRing } from '../progress-ring/ui-progress-ring';

@Component({
  selector: 'll-handbook-summary',
  imports: [TranslatePipe, UiBadge, UiIcon, UiLink, UiButton, UiProgressRing],
  host: { class: 'contents' },
  templateUrl: './handbook-summary.html',
})
export class HandbookSummary extends HandbookPart {
  readonly nextLessonId = input<string | null>(null);
  protected readonly completedActivities = computed(() => this.context().score.done);
  protected readonly totalActivities = computed(() => this.context().score.total);
  protected readonly progressPercent = computed(() => this.context().score.percent);
  protected readonly quizScore = computed(() => this.context().score.quiz);
  protected readonly isCompleted = computed(() => this.context().session.completed);
  protected markLessonCompleted() { this.action.emit({ kind: 'complete' }); }
}
