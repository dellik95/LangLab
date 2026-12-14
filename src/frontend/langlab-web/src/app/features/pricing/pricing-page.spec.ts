import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { vi } from 'vitest';
import { PLAN_CODES, SessionStore } from '../../core/session/session.store';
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

  it('marks ONLY Premium as current plan and Free as included when user has Premium', () => {
    TestBed.configureTestingModule({
      imports: [PricingPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });

    const session = TestBed.inject(SessionStore);
    session.setSession({
      accessToken: 'jwt-prem',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      user: {
        id: 'u-prem',
        email: 'prem@langlab.local',
        displayName: 'Premium User',
        roles: ['Student'],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.premium,
      },
    });

    const fixture = TestBed.createComponent(PricingPage);
    fixture.detectChanges();

    const cards = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('article'),
    ) as HTMLElement[];
    expect(cards.length).toBe(3);

    // Card 0 = Free (must NOT say Поточний тариф!)
    expect(cards[0].textContent ?? '').not.toContain('Поточний тариф');
    expect(cards[0].textContent ?? '').toContain('Входить у ваш тариф');

    // Card 1 = Premium (MUST say Поточний тариф!)
    expect(cards[1].textContent ?? '').toContain('Поточний тариф');

    // Card 2 = Team (must NOT say Поточний тариф!)
    expect(cards[2].textContent ?? '').not.toContain('Поточний тариф');
  });

  it('redirects directly to Stripe Checkout on plan click without an intermediate Country/VAT form', async () => {
    TestBed.configureTestingModule({
      imports: [PricingPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });

    const session = TestBed.inject(SessionStore);
    session.setSession({
      accessToken: 'jwt-free',
      expiresAtUtc: new Date(Date.now() + 60_000).toISOString(),
      user: {
        id: 'u-free',
        email: 'free@langlab.local',
        displayName: 'Free User',
        roles: ['Student'],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
        planCode: PLAN_CODES.free,
      },
    });

    const httpMock = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(PricingPage);
    const redirectSpy = vi
      .spyOn(fixture.componentInstance as unknown as { redirectToCheckout: (url: string) => void }, 'redirectToCheckout')
      .mockImplementation(() => {});

    fixture.detectChanges();
    httpMock.match((r) => r.url.includes('/api/billing/plans') || r.url.includes('/api/billing/status')).forEach((r) =>
      r.flush(r.request.url.includes('/status') ? { provider: 'stripe', paymentsEnabled: true, isDevMode: false } : []),
    );

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('article')) as HTMLElement[];
    const premiumButton = cards[1].querySelector('button') as HTMLButtonElement;
    premiumButton.click();
    fixture.detectChanges();

    // Must NOT render an intermediate Country/VAT pre-checkout panel
    expect(fixture.nativeElement.querySelector('#eu-checkout-panel')).toBeNull();
    expect(fixture.nativeElement.querySelector('#checkout-country')).toBeNull();
    expect(fixture.nativeElement.querySelector('#checkout-vat')).toBeNull();

    const checkoutReq = httpMock.expectOne((r) => r.method === 'POST' && r.url.includes('/api/billing/checkout'));
    expect(checkoutReq.request.body).toEqual({
      planCode: 'premium',
      billingCycle: 'monthly',
      withdrawalWaiverAccepted: true,
    });
    checkoutReq.flush({
      provider: 'stripe',
      sessionId: 'cs_test_direct_123',
      checkoutUrl: 'https://checkout.stripe.com/c/pay/cs_test_direct_123',
      isDevMode: false,
      vatBreakdown: {
        countryCode: 'UA',
        vatRatePercent: 20,
        subtotalCents: 833,
        vatAmountCents: 166,
        totalCents: 999,
        reverseChargeApplied: false,
      },
    });

    await fixture.whenStable();
    expect(redirectSpy).toHaveBeenCalledWith('https://checkout.stripe.com/c/pay/cs_test_direct_123');
    httpMock.verify();
  });
});
