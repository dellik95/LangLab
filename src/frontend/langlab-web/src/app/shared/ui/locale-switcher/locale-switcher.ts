import { Component, inject, output } from '@angular/core';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { I18nStore, UiLocale } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionCoordinator } from '../../../core/session/session-coordinator.service';

@Component({
  selector: 'll-locale-switcher',
  imports: [TranslatePipe],
  template: `
    <div
      role="group"
      [attr.aria-label]="'common.languageSwitcherLabel' | t"
      class="inline-flex items-center rounded-full border border-[var(--color-border)] bg-[var(--color-surface-card)] p-0.5 text-xs font-semibold"
    >
      @for (option of locales; track option) {
        <button
          type="button"
          [attr.aria-pressed]="i18n.locale() === option"
          (click)="selectLocale(option)"
          class="px-2.5 py-1 rounded-full transition-colors cursor-pointer"
          [class.bg-[var(--color-primary-solid)]]="i18n.locale() === option"
          [class.text-white]="i18n.locale() === option"
          [class.text-[var(--color-text-secondary)]]="i18n.locale() !== option"
        >
          {{ option.toUpperCase() }}
        </button>
      }
    </div>
  `,
})
export class LocaleSwitcher {
  protected readonly i18n = inject(I18nStore);
  private readonly sessionCoordinator = inject(SessionCoordinator, { optional: true });
  protected readonly locales: readonly UiLocale[] = [DEFAULT_LOCALES.uk, DEFAULT_LOCALES.en];

  readonly localeChanged = output<UiLocale>();

  protected selectLocale(locale: UiLocale): void {
    if (this.i18n.locale() !== locale) {
      if (this.sessionCoordinator) {
        this.sessionCoordinator.changeUiLocale(locale);
      } else {
        this.i18n.setLocale(locale);
      }
      this.localeChanged.emit(locale);
    }
  }
}
