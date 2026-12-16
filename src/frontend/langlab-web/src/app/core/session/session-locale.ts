import { inject, Service, signal } from '@angular/core';
import { Subject } from 'rxjs';
import { I18nStore, isUiLocale, UiLocale } from '../i18n/i18n.store';
import { DEFAULT_LOCALES } from '../constants/app.constants';

@Service()
export class SessionLocale {
  private readonly i18n = inject(I18nStore);
  readonly failedLocale = signal<UiLocale | null>(null);
  readonly resetProfile = new Subject<UiLocale>();

  reset(value?: string): void {
    const code = value?.trim().toLowerCase() ?? this.i18n.locale();
    const locale = isUiLocale(code) ? code : DEFAULT_LOCALES.defaultUi;
    this.failedLocale.set(null);
    this.resetProfile.next(locale);
    if (value) void this.i18n.setLocale(locale);
  }
}
