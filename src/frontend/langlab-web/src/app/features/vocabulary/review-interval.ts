import { inject } from '@angular/core';
import { I18nStore } from '../../core/i18n/i18n.store';

const MINUTES_PER_DAY = 24 * 60;

export function reviewInterval() {
  const i18n = inject(I18nStore);
  return (days: number) => days < 1
    ? i18n.translate('controls.min', { count: i18n.formatNumber(Math.max(1, Math.round(days * MINUTES_PER_DAY))) })
    : i18n.translate('controls.day', { count: i18n.formatNumber(days, { maximumFractionDigits: 1 }) });
}
