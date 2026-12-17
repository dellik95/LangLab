import { TestBed } from '@angular/core/testing';
import { NEVER, of, throwError } from 'rxjs';
import { SessionStore } from '../session/session.store';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { BillingApiService } from './billing-api.service';
import { BillingAccess, type CheckoutState } from './billing-access';

describe('Checkout confirmation', () => {
  const active = { status: 'Active', planCode: 'premium', planSyncPending: false };
  function setup() {
    vi.useFakeTimers();
    const getMySubscription = vi.fn().mockReturnValue(of(null));
    const reloadAccess = vi.fn().mockResolvedValue(true);
    const planCode = vi.fn().mockReturnValue('free');
    const sessionGeneration = vi.fn().mockReturnValue(1);
    TestBed.configureTestingModule({ providers: [
      { provide: BillingApiService, useValue: { getMySubscription } },
      { provide: SessionCoordinator, useValue: { reloadAccess } },
      { provide: SessionStore, useValue: {
        planCode, sessionGeneration, isAuthenticated: () => true, isOfflineSession: () => false,
      } },
    ] });
    const access = TestBed.inject(BillingAccess);
    const states: CheckoutState[] = [];
    const start = () => access.confirm('cs_test').subscribe(state => states.push(state));
    return { start, states, getMySubscription, reloadAccess, planCode, sessionGeneration };
  }

  afterEach(() => vi.useRealTimers());

  it('waits for the webhook, delivery and the refreshed Identity plan', async () => {
    const test = setup();
    test.getMySubscription.mockReturnValueOnce(of({ status: 'Incomplete' }))
      .mockReturnValueOnce(of({ ...active, planSyncPending: true })).mockReturnValue(of(active));
    const sub = test.start();
    await vi.advanceTimersByTimeAsync(2000);
    expect(test.reloadAccess).not.toHaveBeenCalled();
    await vi.advanceTimersByTimeAsync(2000);
    expect(test.states.at(-1)).toBe('waiting');
    test.planCode.mockReturnValue('premium');
    await vi.advanceTimersByTimeAsync(2000);
    expect(test.states.at(-1)).toBe('active');
    expect(test.getMySubscription.mock.calls).toEqual(Array(4).fill(['cs_test']));
    expect(sub.closed).toBe(true);
  });

  it('bounds a stalled request and retries status only', async () => {
    const test = setup();
    test.getMySubscription.mockReturnValueOnce(NEVER).mockReturnValue(of(active));
    test.start();
    await vi.advanceTimersByTimeAsync(30000);
    expect(test.states).toEqual(['returned', 'pending']);
    test.planCode.mockReturnValue('premium');
    test.start();
    await vi.advanceTimersByTimeAsync(0);
    expect(test.states.at(-1)).toBe('active');
  });

  it('never signals success after a failed profile refresh or lost session', async () => {
    const test = setup();
    test.getMySubscription.mockReturnValueOnce(of(active));
    test.reloadAccess.mockRejectedValueOnce(new Error());
    test.start();
    await vi.advanceTimersByTimeAsync(0);
    expect(test.states.at(-1)).toBe('failed');
    test.start();
    test.sessionGeneration.mockReturnValue(2);
    await vi.advanceTimersByTimeAsync(2000);
    expect(test.states.at(-1)).toBe('failed');
    expect(test.getMySubscription).toHaveBeenCalledTimes(2);
  });

  it('cancels retries when leaving and reports read errors separately', () => {
    const test = setup();
    test.start().unsubscribe();
    vi.advanceTimersByTime(60000);
    expect(test.getMySubscription).toHaveBeenCalledOnce();
    test.getMySubscription.mockReturnValue(throwError(() => new Error()));
    test.start();
    expect(test.states.at(-1)).toBe('failed');
  });
});
