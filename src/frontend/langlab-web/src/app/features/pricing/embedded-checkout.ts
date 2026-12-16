import { ViewportScroller } from '@angular/common';
import { afterNextRender, Component, DestroyRef, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import type { StripeEmbeddedCheckout } from '@stripe/stripe-js';
import { EmbeddedCheckoutDto } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiIcon } from '../../shared/ui';

@Component({
  selector: 'll-embedded-checkout',
  imports: [TranslatePipe, UiAlert, UiBadge, UiIcon],
  template: `
    <section class="mx-auto max-w-6xl px-3 py-5 sm:px-6 sm:py-8" aria-labelledby="checkout-heading">
      <header class="mb-5 flex flex-wrap items-center justify-between gap-x-4 gap-y-1">
        <button type="button" (click)="back.emit()"
          class="inline-flex min-h-11 cursor-pointer items-center gap-1 text-sm font-semibold text-[var(--color-primary-on-soft)] hover:underline">
          <ll-icon name="chevron-left" [size]="16" />
          {{ 'pricing.backToPlans' | t }}
        </button>
        <span class="inline-flex items-center gap-1.5 text-xs font-medium text-[var(--color-text-secondary)]">
          <ll-icon name="lock" [size]="14" /> {{ 'pricing.checkoutSecure' | t }}
        </span>
      </header>
      <div class="overflow-hidden rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] [box-shadow:var(--shadow-card)]">
        <div class="flex items-center gap-3 border-b border-[var(--color-border)] px-5 py-5 sm:gap-4 sm:px-8 sm:py-6">
          <span class="grid size-11 shrink-0 place-items-center rounded-2xl bg-gradient-to-br from-[var(--color-primary-start)] to-[var(--color-primary-end)] text-white [box-shadow:var(--shadow-primary-glow)]">
            <ll-icon name="credit-card" [size]="22" />
          </span>
          <div class="flex flex-wrap items-center gap-x-4 gap-y-1">
            <h1 #heading id="checkout-heading" tabindex="-1"
              class="text-xl font-extrabold tracking-tight text-[var(--color-text-primary)] outline-none sm:text-2xl">
              {{ 'pricing.checkoutTitle' | t }}
            </h1>
            <ll-badge tone="primary">{{ planName() }} · {{ (cycle() === 'annual' ? 'pricing.annual' : 'pricing.monthly') | t }}</ll-badge>
          </div>
        </div>
        @if (loading()) {
          <p role="status" class="py-6 text-center text-[var(--color-text-secondary)]">
            {{ 'pricing.checkoutLoading' | t }}
          </p>
        }
        @if (failed()) {
          <div class="p-6 text-center">
            <ll-alert tone="error" [message]="'pricing.checkoutUnavailable' | t" />
            <button type="button" class="mt-4 cursor-pointer rounded-xl bg-[var(--color-primary-solid)] px-5 py-3 font-semibold text-white"
              (click)="mount()">{{ 'common.retry' | t }}</button>
          </div>
        }
        <div #host class="[overflow-anchor:none]"></div>
      </div>
    </section>
  `,
})
export class EmbeddedCheckout {
  readonly session = input.required<EmbeddedCheckoutDto>();
  readonly planName = input.required<string>();
  readonly cycle = input.required<'monthly' | 'annual'>();
  readonly completed = output<void>();
  readonly back = output<void>();
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  private readonly host = viewChild.required<ElementRef<HTMLElement>>('host');
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');
  private readonly lifetime = inject(DestroyRef);
  private readonly viewport = inject(ViewportScroller);
  private checkout?: StripeEmbeddedCheckout;

  constructor() {
    afterNextRender(() => {
      this.viewport.scrollToPosition([0, 0]);
      this.heading().nativeElement.focus({ preventScroll: true });
      void this.mount();
    });
    this.lifetime.onDestroy(() => this.checkout?.destroy());
  }

  protected async mount(): Promise<void> {
    this.failed.set(false);
    this.loading.set(true);
    try {
      const { publishableKey, clientSecret } = this.session();
      const { loadStripe } = await import('@stripe/stripe-js/pure');
      if (this.lifetime.destroyed) return;
      const stripe = await loadStripe(publishableKey);
      if (this.lifetime.destroyed) return;
      if (!stripe) throw new Error('Stripe unavailable');
      const checkout = await stripe.createEmbeddedCheckoutPage({
        clientSecret,
        onComplete: () => {
          if (!this.lifetime.destroyed) this.completed.emit();
        },
      });
      if (this.lifetime.destroyed) {
        checkout.destroy();
        return;
      }
      this.checkout = checkout;
      checkout.mount(this.host().nativeElement);
    } catch {
      this.checkout?.destroy();
      this.checkout = undefined;
      this.failed.set(true);
    } finally {
      this.loading.set(false);
    }
  }
}
