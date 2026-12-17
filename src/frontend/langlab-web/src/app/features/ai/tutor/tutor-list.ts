import { Component, input, output } from '@angular/core';
import type { AiConversationSummaryDto } from '../../../core/ai/ai.models';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-tutor-list',
  imports: [TranslatePipe, UiIcon],
  host: { class: 'contents' },
  templateUrl: './tutor-list.html',
})
export class TutorList {
  readonly conversations = input.required<readonly AiConversationSummaryDto[]>();
  readonly activeId = input<string>();
  readonly loading = input(false);
  readonly selected = output<AiConversationSummaryDto>();
  readonly remove = output<AiConversationSummaryDto>();
  readonly create = output<void>();
}
