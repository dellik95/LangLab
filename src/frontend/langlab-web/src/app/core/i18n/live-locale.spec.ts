import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { expect, it } from 'vitest';
import { UiModal } from '../../shared/ui/confirm-dialog/ui-modal';
import { UiInput } from '../../shared/ui/input/ui-input';
import { TranslatePipe } from './translate.pipe';
import { I18nStore } from './i18n.store';

@Component({
  imports: [DatePipe, DecimalPipe, UiInput, UiModal, TranslatePipe],
  template: `
    <ll-modal labelledBy="edit-title">
      <h2 id="edit-title">{{ 'translations.edit' | t }}</h2>
      <ll-input inputId="edit-draft" [ariaLabel]="'translations.edit' | t" [(value)]="draft" />
      <span>{{ 2345.67 | number: '1.2-2' : locale() }}</span>
      <time>{{ date | date: 'mediumDate' : 'UTC' : locale() }}</time>
      <bdi lang="es">Hola</bdi>
    </ll-modal>
  `,
})
class LocaleHost {
  readonly locale = inject(I18nStore).intlLocale;
  readonly draft = signal('Чернетка');
  readonly date = new Date('2026-03-10T12:00:00Z');
}

it('updates an open dialog on uk → en → uk without changing the course language, focus or edits', async () => {
  const view = TestBed.createComponent(LocaleHost);
  const i18n = TestBed.inject(I18nStore);
  const el: HTMLElement = view.nativeElement;
  const render = (locale: 'uk' | 'en') => {
    i18n.setLocale(locale);
    view.detectChanges();
    return ['h2', 'span', 'time'].map(tag => el.querySelector(tag)!.textContent);
  };
  const initial = render('uk');
  await view.whenStable();
  const input = el.querySelector('input')!;
  input.focus();
  input.value = 'Привіт';
  input.dispatchEvent(new Event('input'));
  const other = render('en');
  for (const [index, value] of other.entries()) expect(value).not.toEqual(initial[index]);
  expect(input.getAttribute('aria-label')).toBe('Revision text');
  expect(render('uk')).toEqual(initial);
  expect(input.value).toBe('Привіт');
  expect(document.activeElement).toBe(input);
  expect(el.querySelector('bdi')!.lang).toBe('es');
  expect(i18n.has('unknown.example')).toBe(false);
  expect(i18n.translate('unknown.example')).toBe('unknown.example');
});
