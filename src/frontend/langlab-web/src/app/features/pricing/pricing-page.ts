import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { BillingApiService, BillingPlanDto } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PLAN_CODES, SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
} from '../../shared/ui';

type BillingCycle = 'monthly' | 'annual';

interface ComparisonRow {
  readonly featureKey: string;
  readonly freeKey: string;
  readonly premiumKey: string;
  readonly teamKey: string;
  readonly freeIncluded: boolean;
}

const EU_VAT_RATES: Readonly<Record<string, number>> = {
  DE: 19,
  ES: 21,
  FR: 20,
  PL: 23,
  IT: 22,
  NL: 21,
  AT: 20,
  BE: 21,
  PT: 23,
  SE: 25,
  IE: 23,
  CZ: 21,
  UA: 20,
  GB: 20,
  US: 0,
};

const COUNTRY_OPTIONS: readonly UiSelectOption[] = [
  { value: 'DE', label: 'Germany (DE · 19% VAT)' },
  { value: 'ES', label: 'Spain (ES · 21% VAT)' },
  { value: 'PL', label: 'Poland (PL · 23% VAT)' },
  { value: 'FR', label: 'France (FR · 20% VAT)' },
  { value: 'IT', label: 'Italy (IT · 22% VAT)' },
  { value: 'NL', label: 'Netherlands (NL · 21% VAT)' },
  { value: 'AT', label: 'Austria (AT · 20% VAT)' },
  { value: 'CZ', label: 'Czechia (CZ · 21% VAT)' },
  { value: 'UA', label: 'Ukraine (UA · 20% VAT)' },
  { value: 'GB', label: 'United Kingdom (GB · 20% VAT)' },
  { value: 'US', label: 'United States (US · 0% VAT)' },
];

@Component({
  selector: 'll-pricing-page',
  imports: [
    DecimalPipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiCheckbox,
    UiField,
    UiIcon,
    UiInput,
    UiSelect,
  ],
  templateUrl: './pricing-page.html',
})
export class PricingPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly billingApi = inject(BillingApiService);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly countryOptions = COUNTRY_OPTIONS;
  protected readonly billingCycle = signal<BillingCycle>('monthly');
  protected readonly livePlans = signal<readonly BillingPlanDto[]>([]);
  protected readonly checkoutPlan = signal<'premium' | 'team' | null>(null);
  protected readonly countryCode = signal('DE');
  protected readonly vatNumber = signal('');
  protected readonly withdrawalWaiverAccepted = signal(false);
  protected readonly checkingOut = signal(false);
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

  protected readonly checkoutPreview = computed(() => {
    const plan = this.checkoutPlan();
    if (!plan) return null;

    const dto = plan === 'premium' ? this.premiumPlanDto() : this.teamPlanDto();
    const grossCents = dto
      ? this.billingCycle() === 'annual'
        ? dto.annualPriceCents
        : dto.monthlyPriceCents
      : plan === 'premium'
        ? this.billingCycle() === 'annual'
          ? 9588
          : 999
        : this.billingCycle() === 'annual'
          ? 19188
          : 1999;

    const country = this.countryCode();
    const cleanedVat = this.vatNumber().trim().toUpperCase();
    const reverseCharge =
      cleanedVat.length >= 8 &&
      country !== 'IE' &&
      country !== 'US' &&
      (EU_VAT_RATES[country] ?? 0) > 0;
    const vatRate = reverseCharge ? 0 : (EU_VAT_RATES[country] ?? 0);
    const subtotalCents =
      vatRate > 0 ? Math.round(grossCents / (1 + vatRate / 100)) : grossCents;
    const vatCents = grossCents - subtotalCents;
    return {
      subtotalCents,
      vatRate,
      vatCents,
      totalCents: grossCents,
      reverseCharge,
    };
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

  protected onRequestPaidPlan(plan: 'premium' | 'team'): void {
    if (!this.paymentsEnabled()) {
      return;
    }
    if (!this.sessionStore.isAuthenticated()) {
      void this.router.navigate(['/auth/login'], { queryParams: { returnUrl: '/pricing' } });
      return;
    }
    this.checkoutPlan.set(plan);
    this.withdrawalWaiverAccepted.set(false);
    this.checkoutError.set(null);
  }

  protected closeCheckout(): void {
    this.checkoutPlan.set(null);
    this.checkoutError.set(null);
    this.withdrawalWaiverAccepted.set(false);
  }

  protected async submitCheckout(): Promise<void> {
    const plan = this.checkoutPlan();
    if (!plan || !this.withdrawalWaiverAccepted() || this.checkingOut() || !this.paymentsEnabled()) {
      return;
    }

    this.checkingOut.set(true);
    this.checkoutError.set(null);
    try {
      const res = await firstValueFrom(
        this.billingApi.createCheckout({
          planCode: plan,
          billingCycle: this.billingCycle(),
          countryCode: this.countryCode(),
          vatNumber: this.vatNumber().trim() || null,
          withdrawalWaiverAccepted: this.withdrawalWaiverAccepted(),
        }),
      );

      window.location.href = res.checkoutUrl;
    } catch (err: unknown) {
      const httpErr = err as { detail?: string; error?: { detail?: string }; message?: string };
      this.checkoutError.set(httpErr?.detail ?? httpErr?.error?.detail ?? httpErr?.message ?? 'Checkout failed.');
    } finally {
      this.checkingOut.set(false);
    }
  }
}
