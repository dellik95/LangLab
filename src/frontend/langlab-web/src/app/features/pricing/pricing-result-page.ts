import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthApiService } from '../../core/auth/auth-api.service';
import { BillingApiService } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiAlert, UiCard, UiIcon, UiLink, UiStateBox } from '../../shared/ui';

@Component({
  selector: 'll-pricing-result-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiCard, UiIcon, UiLink, UiStateBox],
  template: `
    <section class="max-w-xl mx-auto px-4 py-16">
      <ll-card>
        @if (status() === 'processing') {
          <ll-state-box kind="loading" [title]="'billing.processingCheckout' | t" />
        } @else if (status() === 'success') {
          <div class="text-center space-y-4 py-4">
            <span class="mx-auto inline-flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--color-success)]/15 text-[var(--color-success)]">
              <ll-icon name="check-circle" [size]="28" />
            </span>
            <h1 class="text-2xl font-extrabold text-[var(--color-text-primary)]">
              {{ 'billing.checkoutSuccessTitle' | t }}
            </h1>
            <p class="text-sm text-[var(--color-text-secondary)]">
              {{ 'billing.checkoutSuccessDesc' | t }}
            </p>
            <div class="flex flex-wrap justify-center gap-3 pt-2">
              <a
                routerLink="/app/profile"
                [queryParams]="{ tab: 'billing' }"
                class="inline-flex items-center justify-center rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2.5 text-sm font-bold text-white shadow-sm hover:opacity-95"
              >
                {{ 'billing.viewInvoicesBtn' | t }}
              </a>
              <ll-link to="/app" variant="secondary" size="md">
                {{ 'nav.dashboard' | t }}
              </ll-link>
            </div>
          </div>
        } @else if (status() === 'cancel') {
          <div class="text-center space-y-4 py-4">
            <span class="mx-auto inline-flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--color-warning)]/15 text-[var(--color-warning)]">
              <ll-icon name="alert-triangle" [size]="28" />
            </span>
            <h1 class="text-2xl font-extrabold text-[var(--color-text-primary)]">
              {{ 'billing.checkoutCanceledTitle' | t }}
            </h1>
            <p class="text-sm text-[var(--color-text-secondary)]">
              {{ 'billing.checkoutCanceledDesc' | t }}
            </p>
            <a routerLink="/pricing" class="inline-flex text-sm font-bold text-[var(--color-primary)] hover:underline">
              ← {{ 'nav.pricing' | t }}
            </a>
          </div>
        } @else {
          <div class="space-y-4 py-2">
            <ll-alert tone="error" [message]="errorMessage() || ('common.errorGeneric' | t)" />
            <a routerLink="/pricing" class="inline-flex text-sm font-bold text-[var(--color-primary)] hover:underline">
              ← {{ 'nav.pricing' | t }}
            </a>
          </div>
        }
      </ll-card>
    </section>
  `,
})
export class PricingResultPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly authApi = inject(AuthApiService);
  private readonly billingApi = inject(BillingApiService);
  private readonly sessionStore = inject(SessionStore);

  protected readonly status = signal<'processing' | 'success' | 'cancel' | 'error'>('processing');
  protected readonly errorMessage = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const mode = this.route.snapshot.data['mode'] as 'success' | 'cancel' | undefined;
    if (mode === 'cancel') {
      this.status.set('cancel');
      return;
    }

    const sessionId = this.route.snapshot.queryParamMap.get('session_id');
    const isDev = this.route.snapshot.queryParamMap.get('dev') === '1';

    try {
      if (isDev) {
        this.errorMessage.set('Dev checkout completion is disabled.');
        this.status.set('error');
        return;
      }
      if (!sessionId) {
        this.errorMessage.set('Missing Stripe checkout session reference.');
        this.status.set('error');
        return;
      }
      if (this.sessionStore.isAuthenticated()) {
        try {
          const me = await firstValueFrom(this.authApi.getMe());
          this.sessionStore.updateUser(me);
        } catch {
          // Non-fatal: session will refresh on next navigation
        }
      }
      this.status.set('success');
    } catch (err: unknown) {
      const httpErr = err as { error?: { detail?: string }; message?: string };
      this.errorMessage.set(httpErr?.error?.detail ?? httpErr?.message ?? 'Could not confirm checkout.');
      this.status.set('error');
    }
  }
}
