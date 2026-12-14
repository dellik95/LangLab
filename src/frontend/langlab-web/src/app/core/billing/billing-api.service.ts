import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';

export interface BillingStatusDto {
  readonly provider: string;
  readonly paymentsEnabled: boolean;
  readonly isDevMode: boolean;
}

export interface BillingPlanDto {
  readonly id: string;
  readonly code: string;
  readonly name: string;
  readonly currency: string;
  readonly monthlyPriceCents: number;
  readonly annualPriceCents: number;
  readonly features: readonly string[];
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
}

export interface CheckoutSessionResponseDto {
  readonly provider: string;
  readonly sessionId: string;
  readonly checkoutUrl: string;
  readonly isDevMode: boolean;
  readonly vatBreakdown: VatBreakdownDto;
}

export interface SubscriptionDto {
  readonly id: string;
  readonly planCode: string;
  readonly billingCycle: string;
  readonly status: string;
  readonly provider: string;
  readonly currentPeriodStartUtc: string;
  readonly currentPeriodEndUtc: string;
  readonly gracePeriodEndUtc: string | null;
  readonly cancelAtPeriodEnd: boolean;
  readonly canceledAtUtc: string | null;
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
  private readonly apiBaseUrl = inject(API_BASE_URL);

  private url(path: string): string {
    return buildApiUrl(this.apiBaseUrl, path);
  }

  getBillingStatus(): Observable<BillingStatusDto> {
    return this.http.get<BillingStatusDto>(this.url('/api/billing/status'));
  }

  getPlans(): Observable<readonly BillingPlanDto[]> {
    return this.http.get<readonly BillingPlanDto[]>(this.url('/api/billing/plans'));
  }

  createCheckout(request: CreateCheckoutRequest): Observable<CheckoutSessionResponseDto> {
    return this.http.post<CheckoutSessionResponseDto>(this.url('/api/billing/checkout'), request);
  }

  completeDevCheckout(sessionId: string): Observable<SubscriptionDto> {
    return this.http.post<SubscriptionDto>(this.url('/api/billing/checkout/dev-complete'), { sessionId });
  }

  createPortalSession(): Observable<{ url: string; provider: string }> {
    return this.http.post<{ url: string; provider: string }>(this.url('/api/billing/portal'), {});
  }

  getMySubscription(): Observable<SubscriptionDto | null> {
    return this.http.get<SubscriptionDto | null>(this.url('/api/me/subscription'));
  }

  cancelMySubscription(): Observable<SubscriptionDto> {
    return this.http.post<SubscriptionDto>(this.url('/api/me/subscription/cancel'), {});
  }

  resumeMySubscription(): Observable<SubscriptionDto> {
    return this.http.post<SubscriptionDto>(this.url('/api/me/subscription/resume'), {});
  }

  getMyInvoices(): Observable<readonly InvoiceDto[]> {
    return this.http.get<readonly InvoiceDto[]>(this.url('/api/me/invoices'));
  }

  downloadInvoicePdf(invoiceId: string): Observable<Blob> {
    return this.http.get(this.url(`/api/me/invoices/${encodeURIComponent(invoiceId)}/pdf`), {
      responseType: 'blob',
    });
  }

  getAdminBillingOverview(): Observable<AdminBillingOverviewDto> {
    return this.http.get<AdminBillingOverviewDto>(this.url('/api/admin/billing/overview'));
  }

  adminRefundInvoice(invoiceId: string): Observable<InvoiceDto> {
    return this.http.post<InvoiceDto>(
      this.url(`/api/admin/billing/invoices/${encodeURIComponent(invoiceId)}/refund`),
      {},
    );
  }

  // Notifications & Reminders (#52)
  getReminderPreferences(): Observable<ReminderPreferenceDto> {
    return this.http.get<ReminderPreferenceDto>(this.url('/api/me/reminders'));
  }

  updateReminderPreferences(
    payload: Omit<ReminderPreferenceDto, 'activePushSubscriptions' | 'updatedAtUtc'>,
  ): Observable<ReminderPreferenceDto> {
    return this.http.put<ReminderPreferenceDto>(this.url('/api/me/reminders'), payload);
  }

  sendTestReminder(): Observable<TestReminderResultDto> {
    return this.http.post<TestReminderResultDto>(this.url('/api/me/reminders/test'), {});
  }

  unsubscribeOneClick(token: string): Observable<UnsubscribeResultDto> {
    const params = new HttpParams().set('token', token);
    return this.http.post<UnsubscribeResultDto>(this.url('/api/notifications/unsubscribe'), {}, { params });
  }

  // Public Demo (#54)
  getPublicLanguageDemo(codeOrSlug: string): Observable<PublicLanguageDemoResponse> {
    return this.http.get<PublicLanguageDemoResponse>(
      this.url(`/api/public/demo/languages/${encodeURIComponent(codeOrSlug)}`),
    );
  }

  translateGuestDemo(payload: {
    text: string;
    sourceLanguage: string;
    targetLanguage: string;
    instructionLocale: string;
  }): Observable<PublicDemoTranslateResponse> {
    return this.http.post<PublicDemoTranslateResponse>(this.url('/api/public/demo/translate'), payload);
  }
}
