import { inject, Service } from '@angular/core';
import { catchError, concat, defer, EMPTY, expand, from, map, of, switchMap, takeUntil, takeWhile, timer } from 'rxjs';
import { SessionCoordinator } from '../session/session-coordinator.service';
import { normalizePlan, PLAN_CODES, SessionStore } from '../session/session.store';
import { BillingApiService, SUBSCRIPTION_STATUS, type SubscriptionDto } from './billing-api.service';

const CHECK_INTERVAL_MS = 2_000;
const CONFIRMATION_WINDOW_MS = 30_000;

export type CheckoutState = 'returned' | 'waiting' | 'active' | 'pending' | 'failed' | 'missing' | 'cancel';

export function coversSubscription(effective: string, subscribed: string): boolean {
  const current = normalizePlan(effective);
  const target = normalizePlan(subscribed);
  if (target === PLAN_CODES.free) return false;
  return current === target || current === PLAN_CODES.team ||
    (current === PLAN_CODES.ultra && target === PLAN_CODES.pro);
}

export function grantsAccess(sub: SubscriptionDto) {
  return sub.status === SUBSCRIPTION_STATUS.active || sub.status === SUBSCRIPTION_STATUS.trialing;
}

@Service()
export class BillingAccess {
  private readonly billing = inject(BillingApiService);
  private readonly session = inject(SessionStore);
  private readonly coordinator = inject(SessionCoordinator);

  async refresh(sub: SubscriptionDto): Promise<boolean> {
    if (!grantsAccess(sub) || sub.planSyncPending !== false) return false;
    const updated = await this.coordinator.reloadAccess();
    return updated && coversSubscription(this.session.planCode(), sub.planCode);
  }

  confirm(sessionId: string) {
    const generation = this.session.sessionGeneration();
    const check = () => defer(() => {
      if (!sessionId || !this.session.isAuthenticated() || this.session.isOfflineSession() ||
          this.session.sessionGeneration() !== generation) return of<CheckoutState>('failed');
      return this.billing.getMySubscription(sessionId).pipe(
        switchMap(sub => {
          if (!sub || sub.status === SUBSCRIPTION_STATUS.incomplete) return of<CheckoutState>('waiting');
          if (!grantsAccess(sub)) return of<CheckoutState>('failed');
          return from(this.refresh(sub)).pipe(map((ok): CheckoutState => ok ? 'active' : 'waiting'));
        }),
      );
    });
    const polling = check().pipe(
      expand(state => state === 'waiting' ? timer(CHECK_INTERVAL_MS).pipe(switchMap(check)) : EMPTY),
      takeUntil(timer(CONFIRMATION_WINDOW_MS)),
      catchError(() => of<CheckoutState>('failed')),
    );
    // The deadline also covers a stalled request. Once active or failed, never emit pending.
    return concat(of<CheckoutState>('returned'), polling, of<CheckoutState>('pending')).pipe(
      takeWhile(state => state === 'returned' || state === 'waiting', true),
    );
  }
}
