import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
import { HTTP_HEADERS } from '../constants/app.constants';

export interface BillingStatusDto {
  readonly provider: string;
  readonly paymentsEnabled: boolean;
  readonly embeddedCheckoutEnabled?: boolean;
  readonly teamContactEmail: string;
}

export interface BillingPlanDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly currency: string;
  readonly monthlyPriceCents: number;
  readonly annualPriceCents: number;
  readonly features: readonly string[];
  readonly entitlements: Readonly<Record<string, boolean>>;
  readonly monthlyTokensPerAgent: number;
  readonly monthlyTranslationCharacters: number;
  readonly requiresQuote: boolean;
  readonly displayOrder: number;
}

export interface VatBreakdownDto {
  readonly countryCode: string;
  readonly vatRatePercent: number;
  readonly subtotalCents: number;
  readonly vatAmountCents: number;
  readonly totalCents: number;
  readonly reverseChargeApplied: boolean;
}

export interface CreateCheckoutRequest {
  readonly planCode: string;
  readonly billingCycle: 'monthly' | 'annual';
  readonly countryCode?: string | null;
  readonly vatNumber?: string | null;
  readonly withdrawalWaiverAccepted: boolean;
  readonly embedded?: boolean;
  readonly darkMode?: boolean;
}

export interface EmbeddedCheckoutDto {
  readonly publishableKey: string;
  readonly clientSecret: string;
}

export interface CheckoutSessionResponseDto {
  readonly provider: string;
  readonly sessionId: string;
  readonly checkoutUrl: string | null;
  readonly embeddedCheckout?: EmbeddedCheckoutDto | null;
  readonly vatBreakdown: VatBreakdownDto;
}

export const SUBSCRIPTION_STATUS = {
  incomplete: 'Incomplete',
  active: 'Active',
  trialing: 'Trialing',
  pastDue: 'PastDue',
  canceled: 'Canceled',
  refunded: 'Refunded',
} as const;

export type SubscriptionStatus = typeof SUBSCRIPTION_STATUS[keyof typeof SUBSCRIPTION_STATUS];

export interface SubscriptionDto {
  readonly id: string;
  readonly planCode: string;
  readonly billingCycle: string;
  readonly status: SubscriptionStatus;
  readonly provider: string;
  readonly currentPeriodStartUtc: string;
  readonly currentPeriodEndUtc: string;
  readonly gracePeriodEndUtc: string | null;
  readonly cancelAtPeriodEnd: boolean;
  readonly canceledAtUtc: string | null;
  readonly planSyncPending?: boolean | null;
}

export interface InvoiceDto {
  readonly id: string;
  readonly invoiceNumber: string;
  readonly kind: 'Invoice' | 'CreditNote' | string;
  readonly relatedInvoiceId: string | null;
  readonly planCode: string;
  readonly currency: string;
  readonly subtotalCents: number;
  readonly vatRatePercent: number;
  readonly vatAmountCents: number;
  readonly totalCents: number;
  readonly countryCode: string;
  readonly customerName: string;
  readonly status: string;
  readonly issuedAtUtc: string;
}

export interface AdminBillingOverviewDto {
  readonly plans: readonly BillingPlanDto[];
  readonly recentSubscriptions: readonly SubscriptionDto[];
  readonly recentInvoices: readonly InvoiceDto[];
  readonly totalActiveSubscriptions: number;
  readonly totalPaidRevenueCents: number;
  readonly paymentProvider: string;
}

export interface ReminderPreferenceDto {
  readonly availableDays: readonly string[];
  readonly emailEnabled: boolean;
  readonly pushEnabled: boolean;
  readonly preferredLocalTime: string;
  readonly timezone: string;
  readonly daysOfWeek: readonly string[];
  readonly streakRiskEnabled: boolean;
  readonly srsDueEnabled: boolean;
  readonly quietHoursStart: string;
  readonly quietHoursEnd: string;
  readonly activePushSubscriptions: number;
  readonly updatedAtUtc: string;
}

export interface TestReminderResultDto {
  readonly sent: boolean;
  readonly recipientEmail: string;
  readonly unsubscribeUrl: string;
}

export interface UnsubscribeResultDto {
  readonly unsubscribed: boolean;
  readonly message: string;
}

export interface PublicDemoLessonDto {
  readonly lessonId: string;
  readonly courseTitle: string;
  readonly levelCode: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
}

export interface PublicLanguageDemoResponse {
  readonly code: string;
  readonly slug: string;
  readonly nativeName: string;
  readonly defaultVariant: string;
  readonly accentColor: string;
  readonly publishedCoursesCount: number;
  readonly publishedLessonsCount: number;
  readonly demoLesson: PublicDemoLessonDto | null;
}

export interface PublicDemoTranslateResponse {
  readonly translation: string;
  readonly explanation: string;
  readonly sourceLanguage: string;
  readonly targetLanguage: string;
}

@Service()
export class BillingApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  getBillingStatus(): Observable<BillingStatusDto> {
    return this.http.get<BillingStatusDto>(this.url(API_ROUTES.billingStatus));
  }

  getPlans(): Observable<readonly BillingPlanDto[]> {
    return this.http.get<readonly BillingPlanDto[]>(this.url(API_ROUTES.billingPlans));
  }

  createCheckout(request: CreateCheckoutRequest, idempotencyKey: string): Observable<CheckoutSessionResponseDto> {
    return this.http.post<CheckoutSessionResponseDto>(this.url(API_ROUTES.billingCheckout), request, {
      headers: { [HTTP_HEADERS.idempotencyKey]: idempotencyKey },
    });
  }

  createPortalSession(): Observable<{ url: string; provider: string }> {
    return this.http.post<{ url: string; provider: string }>(this.url(API_ROUTES.billingPortal), {});
  }

  getMySubscription(checkoutSessionId?: string): Observable<SubscriptionDto | null> {
    const params = checkoutSessionId ? new HttpParams().set('checkoutSessionId', checkoutSessionId) : undefined;
    return this.http.get<SubscriptionDto | null>(this.url(API_ROUTES.meSubscription), { params });
  }

  getMyInvoices(): Observable<readonly InvoiceDto[]> {
    return this.http.get<readonly InvoiceDto[]>(this.url(API_ROUTES.meInvoices));
  }

  downloadInvoicePdf(invoiceId: string): Observable<Blob> {
    return this.http.get(this.url(`${API_ROUTES.meInvoices}/${encodeURIComponent(invoiceId)}/pdf`), {
      responseType: 'blob',
    });
  }

  getAdminBillingOverview(): Observable<AdminBillingOverviewDto> {
    return this.http.get<AdminBillingOverviewDto>(this.url(API_ROUTES.adminBillingOverview));
  }

  adminRefundInvoice(invoiceId: string): Observable<InvoiceDto> {
    return this.http.post<InvoiceDto>(
      this.url(`${API_ROUTES.adminBillingInvoices}/${encodeURIComponent(invoiceId)}/refund`),
      {},
    );
  }

  // Notifications & Reminders (#52)
  getReminderPreferences(): Observable<ReminderPreferenceDto> {
    return this.http.get<ReminderPreferenceDto>(this.url(API_ROUTES.meReminders));
  }

  updateReminderPreferences(
    payload: Omit<ReminderPreferenceDto, 'activePushSubscriptions' | 'updatedAtUtc' | 'availableDays'> & {
      readonly expectedUpdatedAtUtc: string;
    },
  ): Observable<ReminderPreferenceDto> {
    return this.http.put<ReminderPreferenceDto>(this.url(API_ROUTES.meReminders), payload);
  }

  sendTestReminder(): Observable<TestReminderResultDto> {
    return this.http.post<TestReminderResultDto>(this.url(`${API_ROUTES.meReminders}/test`), {});
  }

  unsubscribeOneClick(token: string): Observable<UnsubscribeResultDto> {
    const params = new HttpParams().set('token', token);
    return this.http.post<UnsubscribeResultDto>(this.url(API_ROUTES.unsubscribe), {}, { params });
  }

  // Public Demo (#54)
  getPublicLanguageDemo(codeOrSlug: string): Observable<PublicLanguageDemoResponse> {
    return this.http.get<PublicLanguageDemoResponse>(
      this.url(`${API_ROUTES.publicLanguageDemo}/${encodeURIComponent(codeOrSlug)}`),
    );
  }

  translateGuestDemo(payload: {
    text: string;
    sourceLanguage: string;
    targetLanguage: string;
    instructionLocale: string;
  }): Observable<PublicDemoTranslateResponse> {
    return this.http.post<PublicDemoTranslateResponse>(this.url(API_ROUTES.publicDemoTranslation), payload);
  }
}
