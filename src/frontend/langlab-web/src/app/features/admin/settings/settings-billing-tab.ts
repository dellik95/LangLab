import { DatePipe } from '@angular/common';
import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { BillingApiService, type InvoiceDto } from '../../../core/billing/billing-api.service';
import { InvoiceDownload } from '../../../core/billing/invoice-download';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiStatCard,
} from '../../../shared/ui';
import type { SettingsFeedbackEvent } from './settings-config-tab';

@Component({
  selector: 'll-settings-billing-tab',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiStatCard,
  ],
  template: `
    <div class="space-y-5">
      @if (download.failed()) {
        <ll-alert tone="error" [message]="'billing.invoiceDownloadError' | t" />
      }
      @if (billingResource.error()) {
        <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
      } @else if (overview(); as data) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="data.paymentProvider.toUpperCase()" [label]="'admin.billingProviderKpi' | t" tone="primary">
            <ll-icon statIcon name="credit-card" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="data.totalActiveSubscriptions" [label]="'admin.billingActiveSubsKpi' | t" tone="success">
            <ll-icon statIcon name="users" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="revenue()" [label]="'admin.billingRevenueKpi' | t" tone="sky">
            <ll-icon statIcon name="trending-up" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="data.recentInvoices.length" [label]="'billing.invoicesTitle' | t" tone="warm">
            <ll-icon statIcon name="file-text" [size]="20" />
          </ll-stat-card>
        </div>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="layers" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.billingPlansTitle' | t }}
            </h2>
            <div class="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
              @for (plan of data.plans; track plan.id) {
                <div class="rounded-xl border border-[var(--color-border)] p-4 space-y-2">
                  <div class="flex items-center justify-between">
                    <span class="font-extrabold text-sm">{{ plan.name }}</span>
                    <ll-badge tone="primary">{{ plan.code }}</ll-badge>
                  </div>
                  <div class="space-y-0.5 text-[var(--color-text-primary)]">
                    @if (plan.requiresQuote) {
                      <div class="text-xl font-extrabold">{{ 'pricing.byAgreement' | t }}</div>
                    } @else {
                      <div class="text-lg font-extrabold">
                        {{ amount(plan.monthlyPriceCents, plan.currency) }}
                        <span class="text-xs font-normal text-[var(--color-text-secondary)]">
                          {{ 'pricing.monthly' | t }}
                        </span>
                      </div>
                      <div class="text-xs font-semibold text-[var(--color-text-secondary)]">
                        {{ amount(plan.annualPriceCents, plan.currency) }}
                        {{ 'pricing.annual' | t }}
                      </div>
                    }
                  </div>
                  <div class="flex flex-wrap gap-1 pt-1">
                    @for (f of plan.features; track f) {
                      <ll-badge tone="neutral">{{ featureLabel(f) }}</ll-badge>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="file-text" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.billingRecentInvoicesTitle' | t }}
            </h2>

            <div class="overflow-x-auto">
              <table class="w-full text-xs">
                <caption class="sr-only">{{ 'admin.billingRecentInvoicesTitle' | t }}</caption>
                <thead>
                  <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                    <th scope="col" class="py-2 pr-3">#</th>
                    <th scope="col" class="py-2 pr-3">{{ 'billing.invoiceKind' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'controls.customer' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'controls.country' | t }} / {{ 'controls.vat' | t }}</th>
                    <th scope="col" class="py-2 pr-3 text-right">{{ 'controls.total' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                    <th scope="col" class="py-2 pr-3">{{ 'controls.issued' | t }}</th>
                    <th scope="col" class="py-2 text-right">{{ 'common.actions' | t }}</th>
                  </tr>
                </thead>
                <tbody>
                  @for (inv of data.recentInvoices; track inv.id) {
                    <tr class="border-b border-[var(--color-border)]/50">
                      <td class="py-2.5 pr-3 font-mono font-semibold">{{ inv.invoiceNumber }}</td>
                      <td class="py-2.5 pr-3">
                        <ll-badge [tone]="inv.kind === 'CreditNote' ? 'warning' : 'neutral'">
                          {{ (inv.kind === 'CreditNote' ? 'admin.invoiceKindCreditNote' : 'admin.invoiceKindInvoice') | t }}
                        </ll-badge>
                      </td>
                      <td class="py-2.5 pr-3">{{ inv.customerName }}</td>
                      <td class="py-2.5 pr-3">{{ inv.countryCode }} ({{ inv.vatRatePercent }}%)</td>
                      <td class="py-2.5 pr-3 text-right font-mono font-bold">{{ amount(inv.totalCents, inv.currency) }}</td>
                      <td class="py-2.5 pr-3">
                        <ll-badge [tone]="inv.status === 'Paid' ? 'success' : 'neutral'" [dot]="true">
                          {{ inv.status === 'Paid' ? ('admin.invoiceStatusPaid' | t) : inv.status === 'Refunded' ? ('admin.invoiceStatusRefunded' | t) : inv.status }}
                        </ll-badge>
                      </td>
                      <td class="py-2.5 pr-3 text-[var(--color-text-muted)]">
                        {{ inv.issuedAtUtc | date: 'short' : undefined : formatLocale() }}
                      </td>
                      <td class="py-2.5 text-right">
                        <div class="inline-flex items-center gap-1.5">
                          <ll-button size="sm" variant="secondary" [disabled]="!!download.busy()" (clicked)="download.save(inv)">
                            <ll-icon name="download" [size]="13" />
                            PDF
                          </ll-button>
                          @if (inv.kind === 'Invoice' && inv.status === 'Paid') {
                            <ll-button size="sm" variant="danger" [loading]="refundingId() === inv.id" (clicked)="invoiceToRefund.set(inv)">
                              <ll-icon name="rotate-ccw" [size]="13" />
                              {{ 'admin.billingRefundBtn' | t }}
                            </ll-button>
                          }
                        </div>
                      </td>
                    </tr>
                  } @empty {
                    <tr>
                      <td colspan="8" class="py-6 text-center text-[var(--color-text-muted)]">
                        {{ 'billing.noInvoicesYet' | t }}
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        </ll-card>
      }

      <ll-confirm-dialog
        [open]="invoiceToRefund() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="refundMessage()"
        [confirmLabel]="'admin.billingRefundBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [loading]="refundingId() !== null"
        (confirmed)="confirmRefund()"
        (cancelled)="invoiceToRefund.set(null)"
      />
    </div>
  `,
})
export class SettingsBillingTab {
  private readonly i18n = inject(I18nStore);
  private readonly billingApi = inject(BillingApiService);

  readonly feedback = output<SettingsFeedbackEvent>();

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly download = new InvoiceDownload();
  protected readonly invoiceToRefund = signal<InvoiceDto | null>(null);
  protected readonly refundingId = signal<string | null>(null);

  protected readonly billingResource = rxResource({
    stream: () => this.billingApi.getAdminBillingOverview(),
  });

  protected readonly overview = computed(() =>
    this.billingResource.hasValue() ? this.billingResource.value() : null,
  );

  protected readonly refundMessage = computed(() => {
    const inv = this.invoiceToRefund();
    return inv ? this.i18n.translate('editor.refund', { invoice: inv.invoiceNumber }) : '';
  });

  protected readonly revenue = computed(() => {
    const data = this.overview();
    if (!data) return '—';
    const currencies = new Set(
      [...data.plans, ...data.recentInvoices].map((row) => row.currency.toUpperCase()),
    );
    const currency = currencies.size === 1 ? currencies.values().next().value : null;
    return currency ? this.amount(data.totalPaidRevenueCents, currency) : '—';
  });

  reload(): void {
    this.billingResource.reload();
  }

  private static readonly FEATURE_LABEL_KEYS: Readonly<Record<string, string>> = {
    'courses.all_levels': 'pricing.cmpCourses',
    'practice.unlimited': 'pricing.cmpPractice',
    'vocab.tap_translate': 'pricing.cmpVocab',
    'srs.flashcards': 'pricing.cmpSrs',
    'srs.fsrs5': 'admin.planFeatureSrsFsrs5',
    'speech.neural_tts': 'pricing.cmpNeuralTts',
    'ai.all_tools': 'admin.planFeatureAiAllTools',
    'ai.translator': 'pricing.cmpAiTranslator',
    'ai.tutor': 'ai.tutorTitle',
    'ai.exercise_generator': 'ai.genTitle',
    'ai.roleplay': 'ai.roleplayTitle',
    'ai.writing_review': 'ai.writingTitle',
    'ai.pronunciation': 'ai.speakingTitle',
    'analytics.advanced': 'pricing.cmpAnalytics',
    'mobile.offline': 'pricing.cmpOffline',
    'team.manage': 'pricing.cmpTeam',
    'team.reports': 'admin.planFeatureTeamReports',
    'ai.extended_quota': 'admin.planFeatureAiExtendedQuota',
    'streak.1_freeze': 'admin.planFeatureStreak1Freeze',
    'streak.2_freezes': 'admin.planFeatureStreak2Freezes',
  };

  protected featureLabel(featureKey: string): string {
    const i18nKey = SettingsBillingTab.FEATURE_LABEL_KEYS[featureKey];
    return i18nKey ? this.i18n.translate(i18nKey) : featureKey;
  }

  protected amount(cents: number, currency: string): string {
    return new Intl.NumberFormat(this.formatLocale(), { style: 'currency', currency }).format(
      cents / 100,
    );
  }

  protected async confirmRefund(): Promise<void> {
    const inv = this.invoiceToRefund();
    if (!inv || this.refundingId()) return;
    this.refundingId.set(inv.id);
    this.feedback.emit({ tone: 'info', message: null });
    try {
      const creditNote = await firstValueFrom(this.billingApi.adminRefundInvoice(inv.id));
      this.invoiceToRefund.set(null);
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('notices.refund', {
          invoice: inv.invoiceNumber,
          note: creditNote.invoiceNumber,
        }),
      });
      this.billingResource.reload();
    } catch (err: unknown) {
      this.invoiceToRefund.set(null);
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.refundingId.set(null);
    }
  }
}
