import { inject, Injectable } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot, TitleStrategy } from '@angular/router';
import { I18nStore } from '../i18n/i18n.store';

const BRAND_NAME = 'LangLab';

@Injectable({ providedIn: 'root' })
export class LangLabTitleStrategy extends TitleStrategy {
  private readonly title = inject(Title);
  private readonly i18n = inject(I18nStore);

  override updateTitle(snapshot: RouterStateSnapshot): void {
    const titleKey = this.buildTitle(snapshot);
    if (!titleKey) {
      this.title.setTitle(BRAND_NAME);
      return;
    }

    const translated = this.i18n.translate(titleKey);
    const label = translated !== titleKey ? translated : titleKey;
    this.title.setTitle(`${label} — ${BRAND_NAME}`);
  }
}
