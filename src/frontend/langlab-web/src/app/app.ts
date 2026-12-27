import { Component, inject } from '@angular/core';
import { I18nStore } from './core/i18n/i18n.store';
import { SeoMetaService } from './core/seo/seo-meta.service';
import { SessionLocale } from './core/session/session-locale';
import { LocaleRetry } from './shared/ui/locale-switcher/locale-retry';
import { RouterOutlet } from '@angular/router';
import { UiGlobalActivityBar } from './shared/ui/activity-bar/ui-global-activity-bar';
import { WordMenuSelection } from './shared/ui/word-context-menu/word-menu-selection';
import { UiWordContextMenu } from './shared/ui/word-context-menu/ui-word-context-menu';

@Component({
  selector: 'll-root',
  imports: [RouterOutlet, UiGlobalActivityBar, UiWordContextMenu, LocaleRetry],
  template: `
    <ll-global-activity-bar />
    @if (i18n.dictionary()) {
      <router-outlet />
    }
    @if (!i18n.dictionary() && i18n.loadFailure(); as locale) {
      <button type="button" (click)="i18n.setLocale(locale)">
        {{ locale === 'uk' ? 'Спробувати знову' : 'Try again' }}
      </button>
    } @else {
      @defer (when i18n.loadFailure() || sessionLocale.failedLocale()) {
        <ll-locale-retry />
      }
    }
    @defer (when menu.state()) {
      @if (menu.state()) { <ll-word-context-menu /> }
    } @error {
      @if (menu.state()) {
        <button type="button" class="fixed bottom-4 left-4 z-50" (click)="menu.close()">{{ i18n.translate('common.errorGeneric') }} ×</button>
      }
    }
  `,
})
export class App {
  constructor() {
    inject(SeoMetaService).bind();
  }

  protected readonly i18n = inject(I18nStore);
  protected readonly sessionLocale = inject(SessionLocale);
  protected readonly menu = inject(WordMenuSelection);
}
