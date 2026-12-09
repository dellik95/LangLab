import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { UiCheckbox } from './ui-checkbox';

@Component({
  imports: [UiCheckbox],
  template: `
    <ll-checkbox
      inputId="test-cb"
      [(checked)]="accepted"
      label="Accept terms"
      description="Required to continue"
    />
    <ll-checkbox
      inputId="test-sw"
      variant="switch"
      [(checked)]="enabled"
      label="Email reminders"
    />
  `,
})
class CheckboxHost {
  accepted = signal(false);
  enabled = signal(true);
}

describe('UiCheckbox (shared checkbox & switch)', () => {
  it('renders styled checkbox & switch and toggles model values cleanly', () => {
    TestBed.configureTestingModule({ imports: [CheckboxHost] });
    const fixture = TestBed.createComponent(CheckboxHost);
    fixture.detectChanges();

    const cb = fixture.nativeElement.querySelector('#test-cb') as HTMLInputElement;
    const sw = fixture.nativeElement.querySelector('#test-sw') as HTMLInputElement;
    expect(cb.checked).toBe(false);
    expect(sw.checked).toBe(true);

    cb.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.accepted()).toBe(true);

    sw.click();
    fixture.detectChanges();
    expect(fixture.componentInstance.enabled()).toBe(false);
  });
});
