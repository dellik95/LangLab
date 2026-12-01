import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { UiAlert, UiConfirmDialog, UiField, UiPillFilter } from './index';

@Component({
  imports: [UiField, UiAlert, UiConfirmDialog, UiPillFilter],
  template: `
    <ll-field fieldId="email" label="Email" [errorMessage]="fieldError()">
      <input id="email" type="email" />
    </ll-field>
    <ll-alert tone="error" message="Request failed" traceId="abc-123" />
    <ll-pill-filter
      ariaLabel="Levels"
      [options]="options"
      [(selected)]="selected"
    />
    <ll-confirm-dialog
      [open]="dialogOpen()"
      title="Confirm block"
      message="Proceed?"
      (confirmed)="confirmedCount.set(confirmedCount() + 1)"
      (cancelled)="dialogOpen.set(false)"
    />
  `,
})
class SharedUiHost {
  readonly fieldError = signal<string | null>('Invalid email');
  readonly selected = signal('');
  readonly dialogOpen = signal(true);
  readonly confirmedCount = signal(0);
  readonly options = [
    { value: '', label: 'All' },
    { value: 'A1', label: 'A1' },
  ];
}

describe('Shared UI Primitives (#74)', () => {
  it('renders accessible field errors, alert traceId, pill filter, and escape-closable dialog', async () => {
    await TestBed.configureTestingModule({
      imports: [SharedUiHost],
    }).compileComponents();

    const fixture = TestBed.createComponent(SharedUiHost);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('[role="status"]')?.textContent).toContain('Invalid email');
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('traceId: abc-123');
    expect(el.querySelector('[role="dialog"]')).not.toBeNull();

    const a1Btn = Array.from(el.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'A1');
    a1Btn?.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.selected()).toBe('A1');

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();
    expect(fixture.componentInstance.dialogOpen()).toBe(false);
  });
});
