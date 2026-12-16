import { Component, input, output } from '@angular/core';
import { UiButton } from '../../shared/ui';
import type { TeamSummaryDto } from '../../core/teams/teams-api.service';

@Component({
  selector: 'll-team-list',
  imports: [UiButton],
  host: { class: 'contents' },
  templateUrl: './team-list.html',
})
export class TeamList {
  readonly teams = input.required<readonly TeamSummaryDto[]>();
  readonly selectedTeamId = input.required<string | null>();
  readonly selected = output<string>();
}
