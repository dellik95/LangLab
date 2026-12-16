import { Component, input, output } from '@angular/core';
import { UiButton } from '../button/ui-button';
import { UiStateBox } from '../state-box/ui-state-box';

@Component({
  selector: 'll-data-table',
  imports: [UiButton, UiStateBox],
  templateUrl: './ui-data-table.html',
})
export class UiDataTable {
  readonly caption = input.required<string>();
  readonly loading = input(false);
  readonly empty = input(false);
  readonly loadingLabel = input('Loading...');
  readonly emptyTitle = input('No results');
  readonly emptyDescription = input<string | null>(null);
  readonly paginationDisabled = input(false);
  readonly page = input(1);
  readonly totalPages = input(1);
  readonly prevLabel = input('Previous');
  readonly nextLabel = input('Next');
  readonly pageChange = output<number>();
}
