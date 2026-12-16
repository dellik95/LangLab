import type { CreateCheckoutRequest } from './billing-api.service';

const KEY_PREFIX = 'langlab.checkout.v1';
const RANDOM_BYTES = 16;

export const CHECKOUT_ERRORS = {
  expired: 'billing.checkout_expired',
  confirmed: 'billing.checkout_confirmed',
  conflict: 'billing.checkout_key_conflict',
} as const;

// Only the opaque key survives a page reload. No payment URL or customer details go into storage.
export class CheckoutAttempt {
  private readonly pending = new Map<string, string>();

  begin(userId: string, plan: string, cycle: CreateCheckoutRequest['billingCycle'], theme?: 'light' | 'dark') {
    const base = [KEY_PREFIX, userId, plan, cycle].join('.');
    const slot = theme ? base + '.embedded' : base;
    let key = this.pending.get(slot);
    try {
      key ??= sessionStorage.getItem(slot) ?? undefined;
    } catch {
      // Storage may be disabled. Keep the key for the lifetime of the page.
    }
    if (!key) {
      const nonce = typeof crypto.randomUUID === 'function'
        ? crypto.randomUUID()
        : Array.from(crypto.getRandomValues(new Uint8Array(RANDOM_BYTES)), b => b.toString(16).padStart(2, '0')).join('');
      // A retry must send the original Stripe branding even if the user changed themes.
      key = theme ? `${theme}.${nonce}` : nonce;
    }
    this.pending.set(slot, key);
    try {
      sessionStorage.setItem(slot, key);
    } catch {
      // A retry on this page still has the in-memory key.
    }
    return {
      key,
      darkMode: key.startsWith('dark.'),
      finish: () => {
        if (this.pending.get(slot) === key) this.pending.delete(slot);
        try {
          if (sessionStorage.getItem(slot) === key) sessionStorage.removeItem(slot);
        } catch {
          // No persistent storage available.
        }
      },
    };
  }
}
