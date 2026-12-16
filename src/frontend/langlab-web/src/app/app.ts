import { Component, inject } from '@angular/core';
import { SeoMetaService } from './core/seo/seo-meta.service';
import { SessionProfile } from './core/session/session-profile';
import { TranslatePipe } from './core/i18n/translate.pipe';
import { RouterOutlet } from '@angular/router';
import { WordContextMenuService } from './shared/ui/word-context-menu/word-context-menu.service';
import { UiWordContextMenu } from './shared/ui/word-context-menu/ui-word-context-menu';

@Component({
  selector: 'll-root',
  imports: [RouterOutlet, UiWordContextMenu, TranslatePipe],
  template: `
    <router-outlet />
    @if (profile.failedLocale(); as locale) {
      <div role="alert" class="fixed bottom-4 left-1/2 z-50 -translate-x-1/2 rounded-xl bg-[var(--color-surface-card)] p-4 text-sm shadow-lg">
        {{ 'common.localeSaveFailed' | t }}
        <button type="button" class="ml-2 underline" (click)="profile.changeUiLocale(locale)">{{ 'common.retry' | t }}</button>
        <button type="button" class="ml-2 underline" (click)="profile.failedLocale.set(null)">{{ 'common.close' | t }}</button>
      </div>
    }
    @if (menu.state()) { <ll-word-context-menu /> }
  `,
})
export class App {
  constructor() {
    inject(SeoMetaService).bind();
  }

  protected readonly profile = inject(SessionProfile);
  protected readonly menu = inject(WordContextMenuService);
}
