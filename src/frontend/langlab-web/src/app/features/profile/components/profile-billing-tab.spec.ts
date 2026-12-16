import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, Subject } from 'rxjs';
import { vi } from 'vitest';
import { BillingApiService, SUBSCRIPTION_STATUS, SubscriptionStatus } from '../../../core/billing/billing-api.service';
import { ProfileBillingTab } from './profile-billing-tab';

describe('ProfileBillingTab', () => {
  async function render(status: SubscriptionStatus) {
    const portal = new Subject<{ url: string; provider: string }>();
    const createPortalSession = vi.fn(() => portal);
    const billing = {
      getMySubscription: () => of({ status, billingCycle: 'Monthly', cancelAtPeriodEnd: false }),
      getMyInvoices: () => of([]),
      createPortalSession,
    };
    TestBed.configureTestingModule({
      imports: [ProfileBillingTab],
      providers: [provideRouter([]), provideHttpClient(), { provide: BillingApiService, useValue: billing }],
    });
    const fixture = TestBed.createComponent(ProfileBillingTab);
    const redirect = vi
      .spyOn(fixture.componentInstance as unknown as { redirectToPortal(url: string): void }, 'redirectToPortal')
      .mockImplementation(() => {});
    await fixture.whenStable();
    const button = (fixture.nativeElement as HTMLElement).querySelector('ll-button button') as HTMLButtonElement | null;
    return { fixture, button, portal, createPortalSession, redirect };
  }

  it('opens one Stripe portal session even on a double click', async () => {
    const { button, portal, createPortalSession, redirect, fixture } = await render(SUBSCRIPTION_STATUS.active);
    button!.click();
    button!.click();
    expect(createPortalSession).toHaveBeenCalledTimes(1);
    const url = 'https://billing.stripe.com/p/session/test';
    portal.next({ url, provider: 'stripe' });
    await fixture.whenStable();
    expect(redirect).toHaveBeenCalledWith(url);
  });

  it('keeps the user on the profile and offers a retry if opening the portal fails', async () => {
    const { button, portal, redirect, fixture } = await render(SUBSCRIPTION_STATUS.pastDue);
    button!.click();
    portal.error(new Error('Unavailable'));
    await fixture.whenStable();
    expect(redirect).not.toHaveBeenCalled();
    expect(fixture.nativeElement.querySelector('ll-alert')).not.toBeNull();
    expect(button!.disabled).toBe(false);
  });

  it('hides the portal for an incomplete checkout', async () => {
    const { button } = await render(SUBSCRIPTION_STATUS.incomplete);
    expect(button).toBeNull();
  });
});
