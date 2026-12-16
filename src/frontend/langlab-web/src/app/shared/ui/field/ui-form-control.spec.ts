import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { disabled, form, FormField, readonly as readOnly, required, submit } from '@angular/forms/signals';
import { expect, it, vi } from 'vitest';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { UiCheckbox } from '../checkbox/ui-checkbox';
import { parseNumberInput } from '../input/number-input';
import { UiInput } from '../input/ui-input';
import { UiSelect } from '../select/ui-select';
import { UiTextarea } from '../textarea/ui-textarea';
import { UiField } from './ui-field';

const choices = [
  { value: 'start', label: 'Starter' },
  { value: 'old', label: 'Retired', disabled: true },
  { value: 'end', label: 'Advanced' },
];

@Component({
  imports: [FormField, UiField, UiInput, UiTextarea, UiSelect, UiCheckbox],
  template: `
    <ll-field fieldId="title" label="Title" hint="Use a short name"
              [errorMessage]="fields.title().touched() ? fields.title().errors()[0]?.message ?? null : null">
      <ll-input [formField]="fields.title" [clearable]="true" />
    </ll-field>
    <ll-field fieldId="note" label="Note"><ll-textarea [formField]="fields.note" /></ll-field>
    <ll-field fieldId="level" label="Level"><ll-select [formField]="fields.level" [options]="options()" /></ll-field>
    <ll-checkbox inputId="accept" label="Accept" [formField]="fields.accept" />
    <ll-input inputId="legacy" [(value)]="legacy" (valueChange)="changed($event)" />
    <ll-checkbox inputId="legacyCheck" label="Legacy" [(checked)]="legacyCheck" />
  `,
})
class Host {
  readonly locked = signal(false);
  readonly inactive = signal(false);
  readonly options = signal(choices);
  readonly legacy = signal('');
  readonly changed = vi.fn();
  readonly legacyCheck = signal(false);
  readonly data = signal({ title: 'Book', note: '', level: 'start', accept: false });
  readonly fields = form(this.data, path => {
    required(path.title, { message: 'Title required' });
    required(path.accept);
    readOnly(path.note, () => this.locked());
    readOnly(path.level, () => this.locked());
    readOnly(path.accept, () => this.locked());
    disabled(path.title, () => this.inactive());
    disabled(path.level, () => this.inactive());
  });
}

function setup() {
  const fixture = TestBed.createComponent(Host);
  TestBed.inject(I18nStore).setLocale('uk');
  fixture.detectChanges();
  const element: HTMLElement = fixture.nativeElement;
  const get = <T extends HTMLElement = HTMLInputElement>(selector: string) => element.querySelector<T>(selector)!;
  return { fixture, host: fixture.componentInstance, get };
}

it('links the label, hint and errors to the focused element and touches only on leaving the group', async () => {
  const { fixture, host, get } = setup();
  const title = get('#title');
  expect(get<HTMLLabelElement>('label[for="title"]').control).toBe(title);
  expect(title.required).toBe(true);
  expect(title.getAttribute('aria-describedby')).toBe('title-hint');
  const clear = get<HTMLButtonElement>('ll-input button');
  expect(clear.getAttribute('aria-label')).toBe('Очистити поле');
  title.focus();
  clear.focus();
  expect(host.fields.title().touched()).toBe(false);
  clear.click();
  fixture.detectChanges();
  expect(document.activeElement).toBe(title);
  expect(host.data().title).toBe('');
  get('#note').focus();
  fixture.detectChanges();
  expect(host.fields.title().touched()).toBe(true);
  expect(title.getAttribute('aria-invalid')).toBe('true');
  expect(title.getAttribute('aria-describedby')).toBe('title-error');
  expect(get('#title-error').textContent).toContain('Title required');
  await submit(host.fields, {
    action: async () => undefined,
    onInvalid: fields => fields().errorSummary()[0]?.fieldTree().focusBoundControl(),
  });
  expect(document.activeElement).toBe(title);
  host.fields().reset({ title: 'Saved', note: 'Text', level: 'end', accept: true });
  fixture.detectChanges();
  expect(title.value).toBe('Saved');
  expect(get('#note').value).toBe('Text');
  expect(get('#accept').checked).toBe(true);
  expect(host.fields.title().touched()).toBe(false);
  await submit(host.fields, async fields => ({ kind: 'server', fieldTree: fields.title, message: 'Duplicate title' }));
  fixture.detectChanges();
  expect(get('#title-error').textContent).toContain('Duplicate title');
  expect(title.getAttribute('aria-invalid')).toBe('true');
});

it('supports legacy bindings, waits for IME composition, and emits once for each committed edit', () => {
  const { get, host, fixture } = setup();
  const input = get('#legacy');
  input.dispatchEvent(new CompositionEvent('compositionstart'));
  input.value = 'n';
  input.dispatchEvent(new Event('input'));
  expect(host.legacy()).toBe('');
  input.value = 'ñ';
  input.dispatchEvent(new CompositionEvent('compositionend'));
  input.dispatchEvent(new Event('input'));
  expect(host.legacy()).toBe('ñ');
  expect(host.changed).toHaveBeenCalledTimes(1);
  input.value = 'ñ pasted';
  input.dispatchEvent(new InputEvent('input', { inputType: 'insertFromPaste' }));
  expect(host.changed).toHaveBeenCalledTimes(2);
  get('#legacyCheck').click();
  expect(host.legacyCheck()).toBe(true);
  TestBed.inject(I18nStore).setLocale('en');
  fixture.detectChanges();
  expect(get('ll-input button').getAttribute('aria-label')).toBe('Clear field');
});

it('preserves a missing selection, skips disabled options and cancels keyboard navigation with Escape', () => {
  const { get, host, fixture } = setup();
  const trigger = get('#level');
  trigger.focus();
  const press = (key: string) => {
    trigger.dispatchEvent(new KeyboardEvent('keydown', { bubbles: true, cancelable: true, key }));
    fixture.detectChanges();
  };
  press('ArrowDown');
  expect(trigger.getAttribute('aria-activedescendant')).toBe(get('[role="option"]:last-child').id);
  press('Escape');
  expect(host.data().level).toBe('start');
  press('ArrowDown');
  press('Tab');
  expect(trigger.getAttribute('aria-expanded')).toBe('false');
  expect(host.data().level).toBe('start');
  press('ArrowDown');
  press('Enter');
  expect(host.data().level).toBe('end');
  expect(document.activeElement).toBe(trigger);
  expect(host.fields.level().touched()).toBe(false);
  host.options.set([choices[0]]);
  fixture.detectChanges();
  expect(host.data().level).toBe('end');
  expect(trigger.getAttribute('aria-invalid')).toBe('true');
  host.options.set(choices);
  fixture.detectChanges();
  expect(trigger.textContent).toContain('Advanced');
  get('#note').focus();
  expect(host.fields.level().touched()).toBe(true);
});

it('reflects disabled and read-only state on the underlying controls', () => {
  const { get, host, fixture } = setup();
  host.locked.set(true);
  fixture.detectChanges();
  expect(get('#note').readOnly).toBe(true);
  expect(get('#accept').required).toBe(true);
  get('#accept').click();
  expect(host.data().accept).toBe(false);
  get('#level').click();
  fixture.detectChanges();
  expect(get('#level').getAttribute('aria-expanded')).toBe('false');
  host.inactive.set(true);
  fixture.detectChanges();
  expect(get('#title').disabled).toBe(true);
  expect(get('#level').disabled).toBe(true);
});

it('distinguishes zero from missing, non-finite, fractional and out-of-range settings', () => {
  const bounds = { min: 0, max: 1.5 };
  expect(parseNumberInput('0', bounds)).toBe(0);
  expect(parseNumberInput('1.5', bounds)).toBe(1.5);
  for (const raw of ['', ' ', '1e500', 'NaN', '0x1', '-1', '1.6']) expect(parseNumberInput(raw, bounds)).toBeNull();
  expect(parseNumberInput('1.5', { ...bounds, integer: true })).toBeNull();
  expect(parseNumberInput('1.2345', { ...bounds, decimalPlaces: 4 })).toBe(1.2345);
  expect(parseNumberInput('1.23456', { ...bounds, decimalPlaces: 4 })).toBeNull();
  expect(parseNumberInput('1e18', { min: 0, max: null, integer: true })).toBeNull();
});
