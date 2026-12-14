import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { BillingApiService, BillingPlanDto } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PLAN_CODES, SessionStore } from '../../core/session/session.store';
import { UiAlert, UiBadge, UiIcon } from '../../shared/ui';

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
  imports: [RouterLink, TranslatePipe, UiAlert, UiBadge, UiIcon],
  templateUrl: './pricing-page.html',
})
export class PricingPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly billingApi = inject(BillingApiService);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly billingCycle = signal<BillingCycle>('monthly');
  protected readonly livePlans = signal<readonly BillingPlanDto[]>([]);
  protected readonly checkingOutPlan = signal<'premium' | 'team' | null>(null);
  protected readonly checkoutError = signal<string | null>(null);
  protected readonly paymentsEnabled = signal(true);

  protected readonly requestedFeature = computed(
    () => this.route.snapshot.queryParamMap.get('feature'),
  );

  protected readonly currentPlan = computed(() =>
    this.sessionStore.isAuthenticated() ? this.sessionStore.planCode() : null,
  );

  private readonly premiumPlanDto = computed(() =>
    this.livePlans().find((p) => p.code === PLAN_CODES.premium) ?? null,
  );

  private readonly teamPlanDto = computed(() =>
    this.livePlans().find((p) => p.code === PLAN_CODES.team) ?? null,
  );

  protected readonly premiumPrice = computed(() => {
    const dto = this.premiumPlanDto();
    if (dto) {
      const cents =
        this.billingCycle() === 'annual'
          ? Math.round(dto.annualPriceCents / 12)
          : dto.monthlyPriceCents;
      return `€${(cents / 100).toFixed(2)}`;
    }
    return this.billingCycle() === 'annual' ? '€7.99' : '€9.99';
  });

  protected readonly teamPrice = computed(() => {
    const dto = this.teamPlanDto();
    if (dto) {
      const cents =
        this.billingCycle() === 'annual'
          ? Math.round(dto.annualPriceCents / 12)
          : dto.monthlyPriceCents;
      return `€${(cents / 100).toFixed(2)}`;
    }
    return this.billingCycle() === 'annual' ? '€15.99' : '€19.99';
  });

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

  async ngOnInit(): Promise<void> {
    try {
      const [plans, status] = await Promise.all([
        firstValueFrom(this.billingApi.getPlans()),
        firstValueFrom(this.billingApi.getBillingStatus()).catch(() => null),
      ]);
      if (plans.length > 0) {
        this.livePlans.set(plans);
      }
      if (status) {
        this.paymentsEnabled.set(status.paymentsEnabled);
      }
    } catch {
      // Fallback to default static display prices
    }
  }

  protected setBillingCycle(cycle: BillingCycle): void {
    this.billingCycle.set(cycle);
  }

  protected async onRequestPaidPlan(plan: 'premium' | 'team'): Promise<void> {
    if (!this.paymentsEnabled() || this.checkingOutPlan() !== null) {
      return;
    }
    if (!this.sessionStore.isAuthenticated()) {
      void this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/pricing' } });
      return;
    }

    this.checkingOutPlan.set(plan);
    this.checkoutError.set(null);
    try {
      const res = await firstValueFrom(
        this.billingApi.createCheckout({
          planCode: plan,
          billingCycle: this.billingCycle(),
          withdrawalWaiverAccepted: true,
        }),
      );

      this.redirectToCheckout(res.checkoutUrl);
    } catch (err: unknown) {
      const httpErr = err as { detail?: string; error?: { detail?: string }; message?: string };
      this.checkoutError.set(httpErr?.detail ?? httpErr?.error?.detail ?? httpErr?.message ?? 'Checkout failed.');
      this.checkingOutPlan.set(null);
    }
  }

  protected redirectToCheckout(checkoutUrl: string): void {
    window.location.href = checkoutUrl;
  }
}
