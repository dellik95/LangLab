import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { of, switchMap } from 'rxjs';
import { BillingAccess, type CheckoutState } from '../../core/billing/billing-access';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SessionStore } from '../../core/session/session.store';
import { UiAlert, UiButton, UiCard, UiIcon, UiLink, UiStateBox } from '../../shared/ui';

@Component({
  selector: 'll-pricing-result-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiButton, UiCard, UiIcon, UiLink, UiStateBox],
  templateUrl: './pricing-result-page.html',
})
export class PricingResultPage {
  private readonly route = inject(ActivatedRoute);
  private readonly access = inject(BillingAccess);
  private readonly session = inject(SessionStore);
  private readonly params = toSignal(this.route.queryParamMap, { initialValue: this.route.snapshot.queryParamMap });
  private readonly attempt = signal(0);
  private readonly query = computed(() => ({
    id: this.params().get('session_id')?.trim(), attempt: this.attempt(),
    generation: this.session.sessionGeneration(), online: this.session.mode() === 'online',
  }));

  protected readonly status = toSignal(toObservable(this.query).pipe(
    switchMap(({ id, online }) => {
      if (this.route.snapshot.data['mode'] === 'cancel') return of<CheckoutState>('cancel');
      if (!id) return of<CheckoutState>('missing');
      return online ? this.access.confirm(id) : of<CheckoutState>('failed');
    }),
  ), { initialValue: 'returned' as CheckoutState });

  protected retry() {
    this.attempt.update(value => value + 1);
  }
}
