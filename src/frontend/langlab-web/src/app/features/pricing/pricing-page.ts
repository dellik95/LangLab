import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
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
export class PricingPage {
  private readonly route = inject(ActivatedRoute);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly billingCycle = signal<BillingCycle>('monthly');
  protected readonly upgradeRequestedPlan = signal<'premium' | 'team' | null>(null);

  protected readonly requestedFeature = computed(
    () => this.route.snapshot.queryParamMap.get('feature'),
  );

  protected readonly currentPlan = computed(() =>
    this.sessionStore.isAuthenticated() ? this.sessionStore.planCode() : null,
  );

  protected readonly premiumPrice = computed(() =>
    this.billingCycle() === 'annual' ? '€7.99' : '€9.99',
  );

  protected readonly teamPrice = computed(() =>
    this.billingCycle() === 'annual' ? '€15.99' : '€19.99',
  );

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
      featureKey: 'pricing.cmpTeam',
      freeKey: 'pricing.cmpNotIncluded',
      premiumKey: 'pricing.cmpNotIncluded',
      teamKey: 'pricing.cmpTeamIncluded',
      freeIncluded: false,
    },
  ];

  protected setBillingCycle(cycle: BillingCycle): void {
    this.billingCycle.set(cycle);
  }

  protected onRequestPaidPlan(plan: 'premium' | 'team'): void {
    this.upgradeRequestedPlan.set(plan);
  }
}
