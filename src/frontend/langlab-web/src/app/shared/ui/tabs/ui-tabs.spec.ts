import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { expect, it } from 'vitest';
import { UiTabs, UiTabItem } from './ui-tabs';

@Component({
  imports: [UiTabs],
  template: `<ll-tabs [items]="items()" [(activeId)]="value" ariaLabel="Sections">{{ value() }}</ll-tabs>`,
})
class Host {
  readonly value = signal('one');
  readonly items = signal<UiTabItem[]>([
    { id: 'one', label: 'One' }, { id: 'two', label: 'Two', disabled: true }, { id: 'three', label: 'Three' },
  ]);
}

it('links panels and keeps one tab stop across reordering, disabled and removed tabs', () => {
  const fixture = TestBed.createComponent(Host);
  const el: HTMLElement = fixture.nativeElement;
  const host = fixture.componentInstance;
  fixture.detectChanges();
  const selected = () => el.querySelector<HTMLButtonElement>('[role=tab][tabindex="0"]')!;
  const press = (key: string) => {
    selected().dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
    fixture.detectChanges();
    expect(document.activeElement).toBe(selected());
    expect(el.querySelectorAll('[role=tab][tabindex="0"]')).toHaveLength(1);
    const panel = el.querySelector('[role=tabpanel]:not([hidden])')!;
    expect(panel.id).toBe(selected().getAttribute('aria-controls'));
    expect(panel.getAttribute('aria-labelledby')).toBe(selected().id);
  };
  press('ArrowRight');
  expect(host.value()).toBe('three');
  press('ArrowRight');
  expect(host.value()).toBe('one');
  press('ArrowLeft');
  expect(host.value()).toBe('three');
  press('Home');
  expect(host.value()).toBe('one');
  press('End');
  const [first, disabled, last] = host.items();
  host.items.set([last, disabled, first]);
  fixture.detectChanges();
  expect(selected().textContent).toContain('Three');
  host.items.set([disabled, first]);
  fixture.detectChanges();
  expect(host.value()).toBe('one');
  host.items.set([disabled]);
  fixture.detectChanges();
  expect(selected()).toBeNull();
  expect(el.querySelector('[role=tabpanel]:not([hidden])')).toBeNull();
});
