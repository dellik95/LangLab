import { InvoiceDownload } from '../../../core/billing/invoice-download';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { BillingApiService, InvoiceDto } from '../../../core/billing/billing-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiPageHeader, UiStatCard } from '../../../shared/ui';

@Component({
  selector: 'll-admin-settings-page',
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiPageHeader, UiStatCard],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'nav.adminSettings' | t"
        [subtitle]="'admin.settingsSubtitle' | t"
      >
        <ll-icon headerIcon name="settings" [size]="22" />
        <ll-button headerActions variant="secondary" size="sm" (clicked)="overviewResource.reload()">
          <ll-icon name="refresh" [size]="15" />
          {{ 'common.refresh' | t }}
        </ll-button>
      </ll-page-header>

      @if (download.failed()) {
        <ll-alert tone="error" [message]="'billing.invoiceDownloadError' | t" />
      }
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      @if (overviewResource.error()) {
        <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
      } @else if (overview(); as data) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="data.paymentProvider.toUpperCase()" [label]="'admin.billingProviderKpi' | t" tone="primary">
            <ll-icon statIcon name="credit-card" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="data.totalActiveSubscriptions" [label]="'admin.billingActiveSubsKpi' | t" tone="success">
            <ll-icon statIcon name="users" [size]="20" />
          </ll-stat-card>
          <ll-stat-card
            [value]="revenue()"
            [label]="'admin.billingRevenueKpi' | t"
            tone="sky"
          >
            <ll-icon statIcon name="trending-up" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="data.recentInvoices.length" [label]="'billing.invoicesTitle' | t" tone="warm">
            <ll-icon statIcon name="file-text" [size]="20" />
          </ll-stat-card>
        </div>

        <!-- Plans Catalog -->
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
                  <div class="text-xl font-extrabold text-[var(--color-text-primary)]">
                    @if (plan.requiresQuote) {
                      {{ 'pricing.byAgreement' | t }}
                    } @else {
                    {{ amount(plan.monthlyPriceCents, plan.currency) }}<span class="text-xs font-normal text-[var(--color-text-secondary)]">{{ 'pricing.monthly' | t }}</span>
                    · {{ amount(plan.annualPriceCents, plan.currency) }}<span class="text-xs font-normal text-[var(--color-text-secondary)]">{{ 'pricing.annual' | t }}</span>
                    }
                  </div>
                  <div class="flex flex-wrap gap-1 pt-1">
                    @for (f of plan.features; track f) {
                      <ll-badge tone="neutral">{{ f }}</ll-badge>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        </ll-card>

        <!-- Recent Invoices & Refunds (EU VAT + Credit Notes) -->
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
                    <th scope="col" class="py-2 pr-3">Country / VAT</th>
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
                        <ll-badge [tone]="inv.kind === 'CreditNote' ? 'warning' : 'neutral'">{{ inv.kind }}</ll-badge>
                      </td>
                      <td class="py-2.5 pr-3">{{ inv.customerName }}</td>
                      <td class="py-2.5 pr-3">{{ inv.countryCode }} ({{ inv.vatRatePercent }}%)</td>
                      <td class="py-2.5 pr-3 text-right font-mono font-bold">{{ amount(inv.totalCents, inv.currency) }}</td>
                      <td class="py-2.5 pr-3">
                        <ll-badge [tone]="inv.status === 'Paid' ? 'success' : 'neutral'" [dot]="true">{{ inv.status }}</ll-badge>
                      </td>
                      <td class="py-2.5 pr-3 text-[var(--color-text-muted)]">{{ inv.issuedAtUtc | date: 'short' : undefined : formatLocale() }}</td>
                      <td class="py-2.5 text-right">
                        <div class="inline-flex items-center gap-1.5">
                          <ll-button size="sm" variant="secondary" [disabled]="!!download.busy()" (clicked)="download.save(inv)">
                            <ll-icon name="download" [size]="13" />
                            PDF
                          </ll-button>
                          @if (inv.kind === 'Invoice' && inv.status === 'Paid') {
                            <ll-button size="sm" variant="danger" [loading]="refundingId() === inv.id" (clicked)="issueRefund(inv)">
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
    </section>
  `,
})
export class AdminSettingsPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly download = new InvoiceDownload();
  private readonly billingApi = inject(BillingApiService);

  protected readonly refundingId = signal<string | null>(null);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly overviewResource = resource({
    loader: () => firstValueFrom(this.billingApi.getAdminBillingOverview()),
  });

  protected readonly overview = computed(() => this.overviewResource.hasValue() ? this.overviewResource.value() : null);

  protected amount(cents: number, currency: string) {
    return new Intl.NumberFormat(this.formatLocale(), { style: 'currency', currency }).format(cents / 100);
  }

  protected readonly revenue = computed(() => {
    const data = this.overview();
    if (!data) return '—';
    const currencies = new Set([...data.plans, ...data.recentInvoices].map(row => row.currency.toUpperCase()));
    const currency = currencies.size === 1 ? currencies.values().next().value : null;
    return currency ? this.amount(data.totalPaidRevenueCents, currency) : '—';
  });

  protected async issueRefund(inv: InvoiceDto): Promise<void> {
    if (this.refundingId() || !confirm(this.i18n.translate('editor.refund', { invoice: inv.invoiceNumber }))) return;
    this.refundingId.set(inv.id);
    this.feedback.set(null);
    try {
      const creditNote = await firstValueFrom(this.billingApi.adminRefundInvoice(inv.id));
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.refund', { invoice: inv.invoiceNumber, note: creditNote.invoiceNumber }));
      this.overviewResource.reload();
    } catch (err: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.refundingId.set(null);
    }
  }
}
