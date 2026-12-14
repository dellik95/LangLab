import { CheckoutAttempt } from './checkout-attempt';

describe('CheckoutAttempt', () => {
  it('survives reloads and isolates accounts, plans and billing cycles', () => {
    const first = new CheckoutAttempt().begin('buyer', 'premium', 'monthly');
    const page = new CheckoutAttempt();
    const retry = page.begin('buyer', 'premium', 'monthly');
    expect(retry.key).toBe(first.key);
    const others = [
      page.begin('other', 'premium', 'monthly'),
      page.begin('buyer', 'team', 'monthly'),
      page.begin('buyer', 'premium', 'annual'),
    ];
    expect(new Set([first.key, ...others.map(x => x.key)]).size).toBe(4);
    retry.finish();
    const next = page.begin('buyer', 'premium', 'monthly');
    expect(next.key).not.toBe(retry.key);
    first.finish();
    expect(new CheckoutAttempt().begin('buyer', 'premium', 'monthly').key).toBe(next.key);
    for (const attempt of [...others, next]) attempt.finish();
  });
});
