import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PricingPage } from './pricing-page';

describe('PricingPage (#50)', () => {
  it('renders Free, Premium, Team plans and toggles monthly/annual pricing with aria-pressed', () => {
    TestBed.configureTestingModule({
      imports: [PricingPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });

    const fixture = TestBed.createComponent(PricingPage);
    fixture.detectChanges();

    const textBefore = fixture.nativeElement.textContent as string;
    expect(textBefore).toContain('€0');
    expect(textBefore).toContain('€9.99');
    expect(textBefore).toContain('€19.99');

    const toggleButtons = fixture.nativeElement.querySelectorAll('[role="group"] button') as NodeListOf<HTMLButtonElement>;
    expect(toggleButtons.length).toBe(2);
    expect(toggleButtons[0].getAttribute('aria-pressed')).toBe('true');
    expect(toggleButtons[1].getAttribute('aria-pressed')).toBe('false');

    toggleButtons[1].click();
    fixture.detectChanges();

    expect(toggleButtons[1].getAttribute('aria-pressed')).toBe('true');
    const textAfter = fixture.nativeElement.textContent as string;
    expect(textAfter).toContain('€7.99');
    expect(textAfter).toContain('€15.99');
  });
});
