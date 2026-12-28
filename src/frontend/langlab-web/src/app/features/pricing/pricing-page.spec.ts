import { ViewportScroller } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { vi } from 'vitest';
import { loadStripe } from '@stripe/stripe-js/pure';
import type { Stripe } from '@stripe/stripe-js';
import { PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { PricingPage } from './pricing-page';

vi.mock('@stripe/stripe-js/pure', () => ({ loadStripe: vi.fn() }));

const plans = [
  { code: 'free', name: 'Free', currency: 'EUR', monthlyPriceCents: 0, annualPriceCents: 0, monthlyTranslationCharacters: 5_000, entitlements: {} },
  { code: 'pro', name: 'Pro', currency: 'EUR', monthlyPriceCents: 1345, annualPriceCents: 11040, monthlyTokensPerAgent: 100_000, monthlyTranslationCharacters: 50_000, entitlements: {} },
  { code: 'ultra', name: 'Ultra', currency: 'EUR', monthlyPriceCents: 2399, annualPriceCents: 21060, monthlyTokensPerAgent: 300_000, monthlyTranslationCharacters: 150_000, entitlements: {} },
  { code: 'team', name: 'Team', requiresQuote: true, monthlyTokensPerAgent: 500_000, monthlyTranslationCharacters: 250_000, entitlements: { 'team.manage': true } },
];

describe('PricingPage (#50)', () => {
  it('renders Free, Pro, Ultra and Team plans and toggles monthly/annual pricing with aria-pressed', async () => {
    TestBed.configureTestingModule({
      imports: [PricingPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });

    const fixture = TestBed.createComponent(PricingPage);
    fixture.detectChanges();

    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/billing/status').flush({ paymentsEnabled: true });
    http.expectOne('/api/billing/plans').flush(plans);
    await fixture.whenStable();
    fixture.detectChanges();
    const textBefore = fixture.nativeElement.textContent as string;
    expect(textBefore).toMatch(/€|EUR/);
    expect(textBefore).toMatch(/13[,.]45/);
    expect(textBefore).toMatch(/23[,.]99/);

    const toggleButtons = fixture.nativeElement.querySelectorAll('[role="group"] button') as NodeListOf<HTMLButtonElement>;
    expect(toggleButtons.length).toBe(2);
    expect(toggleButtons[0].getAttribute('aria-pressed')).toBe('true');
    expect(toggleButtons[1].getAttribute('aria-pressed')).toBe('false');

    toggleButtons[1].click();
    fixture.detectChanges();

    expect(toggleButtons[1].getAttribute('aria-pressed')).toBe('true');
    const textAfter = fixture.nativeElement.textContent as string;
    expect(textAfter).toMatch(/9[,.]20/);
    expect(textAfter).toMatch(/17[,.]55/);
  });

  it('marks only Pro as current and Free as included', async () => {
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
        planCode: PLAN_CODES.pro,
      },
    });

    const fixture = TestBed.createComponent(PricingPage);
    fixture.detectChanges();

    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/billing/status').flush({ paymentsEnabled: true, teamContactEmail: 'test@example.com' });
    http.expectOne('/api/billing/plans').flush(plans);
    await fixture.whenStable();
    fixture.detectChanges();
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('article');
    expect(cards.length).toBe(4);
    expect(cards[2].textContent).toContain('×3');
    expect(cards[2].textContent).not.toMatch(/300[\s,]?000/);
    expect(cards[3].querySelector('button')).toBeNull();
    expect(cards[3].querySelector('a')?.href).toBe('mailto:test@example.com');
    expect(cards[3].textContent).not.toContain('€');

    // Card 0 = Free (must NOT say Поточний тариф!)
    expect(cards[0].textContent ?? '').not.toContain('Поточний тариф');
    expect(cards[0].textContent ?? '').toContain('Входить у ваш тариф');

    // Card 1 = Pro (MUST say Поточний тариф!)
    expect(cards[1].textContent ?? '').toContain('Поточний тариф');

    // Card 2 = Ultra (must NOT say Поточний тариф!)
    expect(cards[2].textContent ?? '').not.toContain('Поточний тариф');
  });

  it('uses the selected Ultra offer and never sends the quote-only plan to checkout', async () => {
    const { fixture, httpMock } = await prepareCheckout(true, 2);
    await fixture.componentInstance['onRequestPaidPlan']('team');
    httpMock.expectNone('/api/billing/checkout');
    const confirmButton = getConfirmCheckoutButton(fixture.nativeElement);
    confirmButton.click();
    const checkout = httpMock.expectOne('/api/billing/checkout');
    expect(checkout.request.body.planCode).toBe('ultra');
    checkout.flush({}, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    httpMock.verify();
  });

  function getConfirmCheckoutButton(root: HTMLElement): HTMLButtonElement {
    const buttons = Array.from(root.querySelectorAll('ll-modal button')) as HTMLButtonElement[];
    return buttons[buttons.length - 1];
  }

  async function prepareCheckout(embeddedCheckoutEnabled = false, cardIndex = 1) {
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
      r.flush(r.request.url.includes('/status') ? { provider: 'stripe', paymentsEnabled: true, embeddedCheckoutEnabled } : plans),
    );
    await fixture.whenStable();
    fixture.detectChanges();

    // Consent checkbox must NOT appear on the pricing overview before selecting a plan
    expect(fixture.nativeElement.querySelector('#checkout-waiver')).toBeNull();

    const cards = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('article')) as HTMLElement[];
    const planSelectButton = cards[cardIndex].querySelector('button') as HTMLButtonElement;
    planSelectButton.click();
    fixture.detectChanges();

    const confirmButton = getConfirmCheckoutButton(fixture.nativeElement);
    expect(confirmButton.disabled).toBe(true);
    confirmButton.click();
    httpMock.expectNone('/api/billing/checkout');
    fixture.nativeElement.querySelector('#checkout-waiver').click();
    fixture.detectChanges();
    return { premiumButton: confirmButton, fixture, httpMock, redirectSpy };
  }

  it('keeps the key while processing, starts a new intent after expiry and opens billing on confirmation', async () => {
    const { premiumButton, fixture, httpMock, redirectSpy } = await prepareCheckout();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const post = () => {
      premiumButton.click();
      fixture.detectChanges();
      return httpMock.expectOne({ method: 'POST', url: '/api/billing/checkout' });
    };
    const conflict = { status: 409, statusText: 'Conflict' };
    const first = post();
    const key = first.request.headers.get('Idempotency-Key');
    first.flush({ code: 'billing.checkout_in_progress' }, conflict);
    await vi.waitFor(() => expect(premiumButton.disabled).toBe(false));
    const retry = post();
    expect(retry.request.headers.get('Idempotency-Key')).toBe(key);
    retry.flush({ code: 'billing.checkout_expired' }, conflict);
    await vi.waitFor(() => expect(premiumButton.disabled).toBe(false));
    const next = post();
    expect(next.request.headers.get('Idempotency-Key')).not.toBe(key);
    next.flush({ code: 'billing.checkout_confirmed' }, conflict);
    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/app/profile'], { queryParams: { tab: 'billing' } }));
    expect(redirectSpy).not.toHaveBeenCalled();
    httpMock.verify();
  });

  it('mounts Stripe in the page, resumes after back, and navigates only on completion', async () => {
    const { fixture, httpMock, premiumButton, redirectSpy } = await prepareCheckout(true);
    await fixture.whenStable();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    vi.spyOn(TestBed.inject(ViewportScroller), 'scrollToPosition').mockImplementation(() => {});
    const mount = vi.fn();
    const destroy = vi.fn();
    let complete!: () => void;
    const createEmbeddedCheckoutPage = vi.fn(async (options: { onComplete: () => void }) => {
      complete = options.onComplete;
      return { mount, destroy };
    });
    vi.mocked(loadStripe).mockResolvedValue({ createEmbeddedCheckoutPage } as unknown as Stripe);
    const embeddedCheckout = { publishableKey: 'pk_test_example', clientSecret: 'cs_example_secret_fixture' };
    const open = async (button: HTMLButtonElement, mounts: number) => {
      button.click();
      const request = httpMock.expectOne('/api/billing/checkout');
      expect(request.request.body.embedded).toBe(true);
      request.flush({ sessionId: 'cs_example', checkoutUrl: null, embeddedCheckout });
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(mount).toHaveBeenCalledTimes(mounts);
      });
      return request.request.headers.get('Idempotency-Key');
    };
    const key = await open(premiumButton, 1);
    expect(loadStripe).toHaveBeenCalledWith(embeddedCheckout.publishableKey);
    expect(createEmbeddedCheckoutPage).toHaveBeenCalledWith(expect.objectContaining({ clientSecret: embeddedCheckout.clientSecret }));
    expect(JSON.stringify(sessionStorage)).not.toContain(embeddedCheckout.clientSecret);
    expect(navigate).not.toHaveBeenCalled();
    fixture.nativeElement.querySelector('ll-embedded-checkout header button').click();
    fixture.detectChanges();
    expect(destroy).toHaveBeenCalledTimes(1);
    fixture.nativeElement.querySelectorAll('article')[1].querySelector('button').click();
    fixture.detectChanges();
    fixture.nativeElement.querySelector('#checkout-waiver').click();
    fixture.detectChanges();
    expect(await open(getConfirmCheckoutButton(fixture.nativeElement), 2)).toBe(key);
    complete();
    expect(navigate).toHaveBeenCalledWith(['/pricing/success'], { queryParams: { session_id: 'cs_example' } });
    expect(redirectSpy).not.toHaveBeenCalled();
    fixture.destroy();
    expect(destroy).toHaveBeenCalledTimes(2);
    httpMock.verify();
  });

  it('ignores a checkout redirect arriving after navigation away', async () => {
    const { premiumButton, fixture, httpMock, redirectSpy } = await prepareCheckout();
    premiumButton.click();
    const request = httpMock.expectOne({ method: 'POST', url: '/api/billing/checkout' });
    fixture.destroy();
    request.flush({ sessionId: 'cs_example', checkoutUrl: 'https://checkout.stripe.com/example' });
    await Promise.resolve();
    expect(redirectSpy).not.toHaveBeenCalled();
    httpMock.verify();
  });

  it('retries a lost response with the same key and redirects directly to Stripe Checkout', async () => {
    const { premiumButton, fixture, httpMock, redirectSpy } = await prepareCheckout();
    premiumButton.click();
    fixture.detectChanges();

    // Must NOT render an intermediate Country/VAT pre-checkout panel
    expect(fixture.nativeElement.querySelector('#eu-checkout-panel')).toBeNull();
    expect(fixture.nativeElement.querySelector('#checkout-country')).toBeNull();
    expect(fixture.nativeElement.querySelector('#checkout-vat')).toBeNull();

    const first = httpMock.expectOne({ method: 'POST', url: '/api/billing/checkout' });
    const firstKey = first.request.headers.get('Idempotency-Key');
    expect(firstKey).toBeTruthy();
    first.error(new ProgressEvent('error'));
    await vi.waitFor(() => expect(premiumButton.disabled).toBe(false));
    premiumButton.click();
    const checkoutReq = httpMock.expectOne({ method: 'POST', url: '/api/billing/checkout' });
    expect(checkoutReq.request.headers.get('Idempotency-Key')).toBe(firstKey);
    expect(checkoutReq.request.body).toEqual({
      planCode: 'pro',
      billingCycle: 'monthly',
      withdrawalWaiverAccepted: true,
    });
    checkoutReq.flush({
      provider: 'stripe',
      sessionId: 'cs_test_direct_123',
      checkoutUrl: 'https://checkout.stripe.com/c/pay/cs_test_direct_123',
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
