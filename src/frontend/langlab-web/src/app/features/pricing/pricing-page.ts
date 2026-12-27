import { I18nStore } from '../../core/i18n/i18n.store';
import { Component, computed, DestroyRef, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { normalizeHttpError } from '../../core/api/api-error.model';
import { CHECKOUT_ERRORS, CheckoutAttempt } from '../../core/billing/checkout-attempt';
import { BillingApiService, BillingPlanDto, EmbeddedCheckoutDto } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { ThemeService } from '../../core/theme/theme.service';
import { UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon, UiModal } from '../../shared/ui';
import { EmbeddedCheckout } from './embedded-checkout';

type BillingCycle = 'monthly' | 'annual';

const MONTHS_PER_YEAR = 12;
const CENTS_PER_UNIT = 100;
const MIN_RELATIVE_MULTIPLIER = 2;

export interface PlanQuotaDisplay {
  readonly key: string;
  readonly params?: Readonly<Record<string, number>>;
}

@Component({
  selector: 'll-pricing-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiBadge, UiButton, UiCheckbox, UiIcon, UiModal, EmbeddedCheckout],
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
  protected readonly pendingCheckoutPlan = signal<BillingPlanDto | null>(null);
  protected readonly consent = linkedSignal({
    source: () => [this.sessionStore.sessionGeneration(), this.billingCycle(), this.pendingCheckoutPlan()?.code],
    computation: () => false,
  });
  protected readonly pricing = rxResource({
    stream: () => forkJoin({ status: this.billingApi.getBillingStatus(), plans: this.billingApi.getPlans() }),
  });
  private readonly catalog = computed(() => this.pricing.hasValue() ? this.pricing.value() : null);
  protected readonly checkingOutPlan = signal<string | null>(null);
  protected readonly checkoutError = signal<string | null>(null);
  protected readonly paymentsEnabled = computed(() => this.catalog()?.status.paymentsEnabled === true);
  protected readonly blocked = computed(() => !this.paymentsEnabled() || this.checkingOutPlan() !== null);
  protected readonly confirmCheckoutBlocked = computed(() => this.blocked() || !this.consent());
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

  protected readonly plans = computed(() => this.catalog()?.plans ?? []);
  protected readonly contact = computed(() => this.catalog()?.status.teamContactEmail);
  protected readonly planCodes = PLAN_CODES;
  protected readonly freeFeatures = ['pricing.freeBullet1', 'pricing.freeBullet2', 'pricing.freeBullet3', 'pricing.freeBullet4'];
  protected readonly paidFeatures = ['pricing.allTools', 'pricing.neuralTtsBullet', 'pricing.aiTranslatorBullet', 'pricing.premiumBullet6'];
  protected readonly teamFeatures = ['pricing.teamBullet2', 'pricing.teamBullet3', 'pricing.personalQuota'];

  private readonly baseFreeTranslationChars = computed(
    () => this.plans().find(p => p.code === PLAN_CODES.free)?.monthlyTranslationCharacters ?? 0,
  );

  private readonly baseProTokens = computed(
    () => this.plans().find(p => p.code === PLAN_CODES.pro)?.monthlyTokensPerAgent ?? 0,
  );

  protected aiUsageDisplay(plan: BillingPlanDto): PlanQuotaDisplay {
    if (!plan.monthlyTokensPerAgent || plan.monthlyTokensPerAgent <= 0) {
      return { key: 'pricing.cmpNotIncluded' };
    }
    const base = this.baseProTokens();
    if (base > 0 && plan.monthlyTokensPerAgent > base) {
      const multiplier = Math.max(MIN_RELATIVE_MULTIPLIER, Math.round(plan.monthlyTokensPerAgent / base));
      return {
        key: plan.requiresQuote ? 'pricing.ownerAiMultiplier' : 'pricing.aiUsageMultiplier',
        params: { multiplier },
      };
    }
    return { key: plan.requiresQuote ? 'pricing.ownerAiStandard' : 'pricing.aiUsageStandard' };
  }

  protected translationDisplay(plan: BillingPlanDto): PlanQuotaDisplay {
    if (!plan.monthlyTranslationCharacters || plan.monthlyTranslationCharacters <= 0) {
      return { key: 'pricing.cmpNotIncluded' };
    }
    const base = this.baseFreeTranslationChars();
    if (plan.code === PLAN_CODES.free || base <= 0 || plan.monthlyTranslationCharacters <= base) {
      return { key: 'pricing.translationBaseQuota' };
    }
    const multiplier = Math.max(MIN_RELATIVE_MULTIPLIER, Math.round(plan.monthlyTranslationCharacters / base));
    return {
      key: plan.requiresQuote ? 'pricing.ownerTranslationMultiplier' : 'pricing.translationMultiplier',
      params: { multiplier },
    };
  }

  protected price(plan: BillingPlanDto, annualTotal = false): string {
    const cents = annualTotal ? plan.annualPriceCents : this.billingCycle() === 'annual'
      ? Math.round(plan.annualPriceCents / MONTHS_PER_YEAR) : plan.monthlyPriceCents;
    return new Intl.NumberFormat(this.i18n.intlLocale(), {
      style: 'currency', currency: plan.currency,
    }).format(cents / CENTS_PER_UNIT);
  }

  protected readonly comparisonRows = [
    { label: 'pricing.cmpCourses', key: ENTITLEMENT_KEYS.coursesAllLevels, basic: 'pricing.cmpCoursesFree', paid: 'pricing.cmpCoursesPaid' },
    { label: 'pricing.cmpPractice', key: ENTITLEMENT_KEYS.practiceUnlimited, basic: 'pricing.cmpPracticeFree', paid: 'pricing.cmpPracticePaid' },
    { label: 'pricing.cmpVocab', key: ENTITLEMENT_KEYS.vocabTapTranslate, basic: 'pricing.cmpVocabFree', paid: 'pricing.cmpVocabPaid' },
    { label: 'pricing.cmpSrs', key: ENTITLEMENT_KEYS.srsFlashcards, basic: 'pricing.cmpNotIncluded', paid: 'pricing.cmpSrsPaid' },
    { label: 'pricing.cmpNeuralTts', key: ENTITLEMENT_KEYS.speechNeuralTts, basic: 'pricing.cmpNeuralTtsFree', paid: 'pricing.cmpNeuralTtsPaid' },
    { label: 'pricing.cmpAiTranslator', key: ENTITLEMENT_KEYS.aiTranslator, basic: 'pricing.cmpNotIncluded', paid: 'pricing.cmpAiTranslatorPaid' },
    { label: 'pricing.cmpAnalytics', key: ENTITLEMENT_KEYS.analyticsAdvanced, basic: 'pricing.cmpAnalyticsFree', paid: 'pricing.cmpAnalyticsPremium' },
    { label: 'pricing.cmpOffline', key: ENTITLEMENT_KEYS.mobileOffline, basic: 'pricing.cmpNotIncluded', paid: 'pricing.cmpOfflinePaid' },
    { label: 'pricing.cmpTeam', key: ENTITLEMENT_KEYS.teamManage, basic: 'pricing.cmpNotIncluded', paid: 'pricing.cmpTeamIncluded' },
  ];

  protected setBillingCycle(cycle: BillingCycle): void {
    if (!this.checkingOutPlan()) this.billingCycle.set(cycle);
  }

  protected openCheckoutConfirmation(planCode: string): void {
    const requested = this.plans().find(item => item.code === planCode);
    if (!requested || requested.requiresQuote || !requested.monthlyPriceCents || this.blocked()) return;
    const user = this.sessionStore.user();
    if (!user || !this.sessionStore.isAuthenticated()) {
      const returnUrl = this.router.serializeUrl(this.router.createUrlTree(['/pricing'], {
        queryParams: { cycle: this.billingCycle(), feature: this.requestedFeature() },
      }));
      void this.router.navigate(['/auth/login'], { queryParams: { returnUrl } });
      return;
    }

    this.checkoutError.set(null);
    this.pendingCheckoutPlan.set(requested);
  }

  protected closeCheckoutConfirmation(): void {
    if (!this.checkingOutPlan()) {
      this.pendingCheckoutPlan.set(null);
    }
  }

  protected async onRequestPaidPlan(plan: string): Promise<void> {
    const requested = this.plans().find(item => item.code === plan);
    if (!requested || requested.requiresQuote || !requested.monthlyPriceCents || this.confirmCheckoutBlocked()) return;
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
      this.pendingCheckoutPlan.set(null);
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
        this.pendingCheckoutPlan.set(null);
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
