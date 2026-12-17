import { I18nStore } from '../../core/i18n/i18n.store';
import { Component, computed, DestroyRef, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { normalizeHttpError } from '../../core/api/api-error.model';
import { CHECKOUT_ERRORS, CheckoutAttempt } from '../../core/billing/checkout-attempt';
import { BillingApiService, BillingPlanDto, EmbeddedCheckoutDto } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { ThemeService } from '../../core/theme/theme.service';
import { UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon } from '../../shared/ui';
import { EmbeddedCheckout } from './embedded-checkout';

type BillingCycle = 'monthly' | 'annual';

interface ComparisonRow {
  readonly featureKey: string;
  readonly freeKey: string;
  readonly premiumKey: string;
  readonly teamKey: string;
  readonly freeIncluded: boolean;
}

@Component({
  selector: 'll-pricing-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon, EmbeddedCheckout],
  templateUrl: './pricing-page.html',
})
export class PricingPage {
  private readonly destroy = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly checkout = new CheckoutAttempt();
  private readonly theme = inject(ThemeService);
  private readonly billingApi = inject(BillingApiService);
  protected readonly sessionStore = inject(SessionStore);

  private readonly i18n = inject(I18nStore);
  protected readonly billingCycle = signal<BillingCycle>(
    this.route.snapshot.queryParamMap.get('cycle') === 'annual' ? 'annual' : 'monthly',
  );
  protected readonly consent = linkedSignal({
    source: () => [this.sessionStore.sessionGeneration(), this.billingCycle()],
    computation: () => false,
  });
  protected readonly pricing = rxResource({
    stream: () => forkJoin({ status: this.billingApi.getBillingStatus(), plans: this.billingApi.getPlans() }),
  });
  private readonly catalog = computed(() => this.pricing.hasValue() ? this.pricing.value() : null);
  protected readonly checkingOutPlan = signal<'premium' | 'team' | null>(null);
  protected readonly checkoutError = signal<string | null>(null);
  protected readonly paymentsEnabled = computed(() => this.catalog()?.status.paymentsEnabled === true);
  protected readonly blocked = computed(() => !this.paymentsEnabled() || this.checkingOutPlan() !== null ||
    (this.sessionStore.isAuthenticated() && !this.consent()));
  private readonly embeddedSession = signal<{
    userId: string;
    session: EmbeddedCheckoutDto;
    planName: string;
    cycle: BillingCycle;
    sessionId: string;
    finish: () => void;
  } | null>(null);

  protected readonly embedded = computed(() => {
    const current = this.embeddedSession();
    return current?.userId === this.sessionStore.user()?.id ? current : null;
  });

  protected closeEmbedded(): void {
    this.embeddedSession.set(null);
  }

  protected readonly requestedFeature = computed(
    () => this.route.snapshot.queryParamMap.get('feature'),
  );

  protected readonly currentPlan = computed(() =>
    this.sessionStore.isAuthenticated() ? this.sessionStore.planCode() : null,
  );

  protected readonly premium = computed(() => this.plan(PLAN_CODES.premium));
  protected readonly team = computed(() => this.plan(PLAN_CODES.team));
  protected readonly free = computed(() => this.plan(PLAN_CODES.free));

  private plan(code: string): BillingPlanDto | undefined {
    return this.catalog()?.plans.find(plan => plan.code === code);
  }

  protected price(plan: BillingPlanDto | undefined, annualTotal = false): string {
    if (!plan) return '—';
    const monthsPerYear = 12;
    const centsPerUnit = 100;
    const cents = annualTotal ? plan.annualPriceCents : this.billingCycle() === 'annual'
      ? Math.round(plan.annualPriceCents / monthsPerYear) : plan.monthlyPriceCents;
    return new Intl.NumberFormat(this.i18n.intlLocale(), {
      style: 'currency', currency: plan.currency,
    }).format(cents / centsPerUnit);
  }

  protected readonly isFreeCurrent = computed(() => this.currentPlan() === PLAN_CODES.free);
  protected readonly isPremiumCurrent = computed(() => this.currentPlan() === PLAN_CODES.premium);
  protected readonly isTeamCurrent = computed(() => this.currentPlan() === PLAN_CODES.team);

  protected readonly comparisonRows: readonly ComparisonRow[] = [
    {
      featureKey: 'pricing.cmpCourses',
      freeKey: 'pricing.cmpCoursesFree',
      premiumKey: 'pricing.cmpCoursesPaid',
      teamKey: 'pricing.cmpCoursesPaid',
      freeIncluded: true,
    },
    {
      featureKey: 'pricing.cmpPractice',
      freeKey: 'pricing.cmpPracticeFree',
      premiumKey: 'pricing.cmpPracticePaid',
      teamKey: 'pricing.cmpPracticePaid',
      freeIncluded: true,
    },
    {
      featureKey: 'pricing.cmpVocab',
      freeKey: 'pricing.cmpVocabFree',
      premiumKey: 'pricing.cmpVocabPaid',
      teamKey: 'pricing.cmpVocabPaid',
      freeIncluded: true,
    },
    {
      featureKey: 'pricing.cmpSrs',
      freeKey: 'pricing.cmpNotIncluded',
      premiumKey: 'pricing.cmpSrsPaid',
      teamKey: 'pricing.cmpSrsPaid',
      freeIncluded: false,
    },
    {
      featureKey: 'pricing.cmpAiTools',
      freeKey: 'pricing.cmpNotIncluded',
      premiumKey: 'pricing.cmpAiPremium',
      teamKey: 'pricing.cmpAiTeam',
      freeIncluded: false,
    },
    {
      featureKey: 'pricing.cmpAnalytics',
      freeKey: 'pricing.cmpAnalyticsFree',
      premiumKey: 'pricing.cmpAnalyticsPremium',
      teamKey: 'pricing.cmpAnalyticsTeam',
      freeIncluded: true,
    },
    {
      featureKey: 'pricing.cmpOffline',
      freeKey: 'pricing.cmpNotIncluded',
      premiumKey: 'pricing.cmpOfflinePaid',
      teamKey: 'pricing.cmpOfflinePaid',
      freeIncluded: false,
    },
    {
      featureKey: 'pricing.cmpTeam',
      freeKey: 'pricing.cmpNotIncluded',
      premiumKey: 'pricing.cmpNotIncluded',
      teamKey: 'pricing.cmpTeamIncluded',
      freeIncluded: false,
    },
  ];

  protected setBillingCycle(cycle: BillingCycle): void {
    if (!this.checkingOutPlan()) this.billingCycle.set(cycle);
  }

  protected async onRequestPaidPlan(plan: 'premium' | 'team'): Promise<void> {
    const requested = this.plan(plan);
    if (!requested || this.blocked()) return;
    const user = this.sessionStore.user();
    if (!user || !this.sessionStore.isAuthenticated()) {
      const returnUrl = this.router.serializeUrl(this.router.createUrlTree(['/pricing'], {
        queryParams: { cycle: this.billingCycle(), feature: this.requestedFeature() },
      }));
      void this.router.navigate(['/auth/login'], { queryParams: { returnUrl } });
      return;
    }

    const cycle = this.billingCycle();
    const embedded = this.catalog()?.status.embeddedCheckoutEnabled;
    const generation = this.sessionStore.sessionGeneration();
    const attempt = this.checkout.begin(user.id, plan, cycle, embedded ? this.theme.resolvedTheme() : undefined);
    this.checkingOutPlan.set(plan);
    this.checkoutError.set(null);
    try {
      const res = await firstValueFrom(
        this.billingApi.createCheckout({
          planCode: plan,
          billingCycle: cycle,
          withdrawalWaiverAccepted: this.consent(),
          ...(embedded && { embedded, darkMode: attempt.darkMode }),
        }, attempt.key),
      );

      if (this.destroy.destroyed || this.sessionStore.sessionGeneration() !== generation || this.sessionStore.user()?.id !== user.id) {
        this.checkingOutPlan.set(null);
        return;
      }
      if (res.embeddedCheckout) {
        this.embeddedSession.set({
          userId: user.id,
          session: res.embeddedCheckout,
          planName: requested.name,
          cycle,
          sessionId: res.sessionId,
          finish: attempt.finish,
        });
        this.checkingOutPlan.set(null);
        return;
      }
      if (!res.checkoutUrl) throw new Error('Missing Stripe checkout session');
      this.redirectToCheckout(res.checkoutUrl);
      attempt.finish();
    } catch (err: unknown) {
      this.checkingOutPlan.set(null);
      if (this.destroy.destroyed || this.sessionStore.sessionGeneration() !== generation) return;
      const { code, detail, title } = normalizeHttpError(err);
      if (code === CHECKOUT_ERRORS.confirmed) {
        attempt.finish();
        await this.router.navigate(['/app/profile'], { queryParams: { tab: 'billing' } });
        return;
      }
      if (code === CHECKOUT_ERRORS.expired || code === CHECKOUT_ERRORS.conflict) attempt.finish();
      this.checkoutError.set(detail || title);
    }
  }

  protected completeEmbedded(): void {
    const checkout = this.embedded();
    if (!checkout) return;
    checkout.finish();
    void this.router.navigate(['/pricing/success'], { queryParams: { session_id: checkout.sessionId } });
  }

  protected redirectToCheckout(checkoutUrl: string): void {
    window.location.href = checkoutUrl;
  }
}
