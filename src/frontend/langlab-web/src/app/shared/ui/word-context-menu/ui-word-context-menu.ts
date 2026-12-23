import { Component } from '@angular/core';
import { WordMenuCoordinator } from './word-menu-coordinator';
import { WordMenuPanel } from './word-menu-panel';

@Component({
  selector: 'll-word-context-menu',
  imports: [WordMenuPanel],
  template: `
    <ll-word-menu-panel [view]="menu.view()" (dismissed)="menu.close()"
      (translate)="menu.translate()" (toggleContext)="menu.toggleContext()" (add)="menu.add()" (save)="menu.saveManual()" (cancel)="menu.cancelManual()"
      (translationChange)="menu.translation.set($event)" (copy)="menu.copy()" (speak)="menu.speak()" />
  `,
})
export class UiWordContextMenu {
  protected readonly menu = new WordMenuCoordinator();
}
