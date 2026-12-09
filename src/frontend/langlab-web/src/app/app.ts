import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { WordContextMenuService } from './shared/ui/word-context-menu/word-context-menu.service';
import { UiWordContextMenu } from './shared/ui/word-context-menu/ui-word-context-menu';

@Component({
  selector: 'll-root',
  imports: [RouterOutlet, UiWordContextMenu],
  template: `<router-outlet />@if (menu.state()) { <ll-word-context-menu /> }`,
})
export class App {
  protected readonly menu = inject(WordContextMenuService);
}
