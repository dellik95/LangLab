import { TestBed } from '@angular/core/testing';
import { expect, it } from 'vitest';
import { UiPillFilter } from './ui-pill-filter';

it('keeps focus and selection on the same filter when the options change order', () => {
  const fixture = TestBed.createComponent(UiPillFilter);
  const group: HTMLElement = fixture.nativeElement;
  const setOptions = (values: string[]) => {
    fixture.componentRef.setInput('options', values.map(value => ({ value, label: value })));
    fixture.detectChanges();
  };
  fixture.componentRef.setInput('ariaLabel', 'Level');
  setOptions(['A1', 'B1', 'B2']);
  const selected = group.querySelectorAll('button')[1];
  selected.click();
  selected.focus();
  setOptions(['B2', 'A1', 'A2', 'B1']);
  expect(group.querySelectorAll('button')[3]).toBe(selected);
  expect(document.activeElement).toBe(selected);
  expect(selected.getAttribute('aria-pressed')).toBe('true');
  expect(fixture.componentInstance.selected()).toBe('B1');
});
