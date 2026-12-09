import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { BillingApiService, InvoiceDto } from '../../../core/billing/billing-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../core/session/session.store';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-profile-billing-tab',
  imports: [DatePipe, DecimalPipe, RouterLink, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon],
  template: `
    <div class="space-y-5">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-card>
        <div class="flex flex-wrap items-center justify-between gap-4">
          <div class="space-y-1">
            <div class="flex items-center gap-2">
              <ll-icon name="credit-card" [size]="18" class="text-[var(--color-primary)]" />
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                {{ 'billing.subscriptionTitle' | t }}
              </h2>
              <ll-badge tone="primary">{{ session.planCode().toUpperCase() }}</ll-badge>
            </div>
            @if (subscription(); as sub) {
              @if (sub.status === 'Active' || sub.status === 'Trialing') {
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ sub.status }} · {{ sub.billingCycle }} · {{ 'billing.periodUntil' | t }}
                  <strong>{{ sub.currentPeriodEndUtc | date: 'mediumDate' }}</strong>
                  @if (sub.cancelAtPeriodEnd) {
                    · <span class="text-[var(--color-warning)] font-semibold">{{ 'billing.cancelingAtEnd' | t }}</span>
                  }
                </p>
              } @else if (session.planCode() === 'free') {
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'billing.freePlanNote' | t }}
                </p>
              } @else {
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'billing.activeManagedPlanNote' | t }}
                </p>
              }
            } @else if (session.planCode() === 'free') {
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'billing.freePlanNote' | t }}
              </p>
            } @else {
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'billing.activeManagedPlanNote' | t }}
              </p>
            }
          </div>

          <div class="flex flex-wrap items-center gap-2">
            <a
              routerLink="/pricing"
              class="inline-flex items-center gap-1.5 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-3.5 py-2 text-xs font-bold text-white shadow-sm hover:opacity-95"
            >
              <ll-icon name="sparkles" [size]="14" />
              {{ 'billing.changePlanBtn' | t }}
            </a>
            @if (subscription(); as sub) {
              @if (sub.status === 'Active' && !sub.cancelAtPeriodEnd) {
                <ll-button size="sm" variant="danger" [loading]="busy()" (clicked)="cancelSubscription()">
                  {{ 'billing.cancelSubBtn' | t }}
                </ll-button>
              } @else if (sub.status === 'Active' && sub.cancelAtPeriodEnd) {
                <ll-button size="sm" variant="secondary" [loading]="busy()" (clicked)="resumeSubscription()">
                  {{ 'billing.resumeSubBtn' | t }}
                </ll-button>
              }
            }
          </div>
        </div>
      </ll-card>

      <ll-card>
        <div class="space-y-3">
          <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="file-text" [size]="16" class="text-[var(--color-primary)]" />
            {{ 'billing.invoicesTitle' | t }}
          </h3>

          <div class="overflow-x-auto">
            <table class="w-full text-xs">
              <thead>
                <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                  <th class="py-2 pr-3">#</th>
                  <th class="py-2 pr-3">{{ 'billing.invoiceKind' | t }}</th>
                  <th class="py-2 pr-3">{{ 'admin.planColumn' | t }}</th>
                  <th class="py-2 pr-3 text-right">VAT</th>
                  <th class="py-2 pr-3 text-right">Total</th>
                  <th class="py-2 pr-3">{{ 'common.status' | t }}</th>
                  <th class="py-2 text-right">PDF</th>
                </tr>
              </thead>
              <tbody>
                @for (inv of invoices(); track inv.id) {
                  <tr class="border-b border-[var(--color-border)]/50">
                    <td class="py-2.5 pr-3 font-mono font-semibold">{{ inv.invoiceNumber }}</td>
                    <td class="py-2.5 pr-3">
                      <ll-badge [tone]="inv.kind === 'CreditNote' ? 'warning' : 'neutral'">{{ inv.kind }}</ll-badge>
                    </td>
                    <td class="py-2.5 pr-3 uppercase font-semibold">{{ inv.planCode }}</td>
                    <td class="py-2.5 pr-3 text-right font-mono">
                      {{ inv.vatRatePercent }}% (€{{ inv.vatAmountCents / 100 | number: '1.2-2' }})
                    </td>
                    <td class="py-2.5 pr-3 text-right font-mono font-bold">
                      €{{ inv.totalCents / 100 | number: '1.2-2' }}
                    </td>
                    <td class="py-2.5 pr-3">
                      <ll-badge [tone]="inv.status === 'Paid' ? 'success' : 'neutral'" [dot]="true">{{ inv.status }}</ll-badge>
                    </td>
                    <td class="py-2.5 text-right">
                      <ll-button size="sm" variant="secondary" (clicked)="downloadPdf(inv)">
                        <ll-icon name="download" [size]="13" />
                        PDF
                      </ll-button>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="7" class="py-6 text-center text-[var(--color-text-muted)]">
                      {{ 'billing.noInvoicesYet' | t }}
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      </ll-card>
    </div>
  `,
})
export class ProfileBillingTab {
  private readonly billingApi = inject(BillingApiService);
  protected readonly session = inject(SessionStore);

  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly subResource = resource({
    loader: () => firstValueFrom(this.billingApi.getMySubscription()),
  });

  private readonly invoicesResource = resource({
    loader: () => firstValueFrom(this.billingApi.getMyInvoices()),
  });

  protected readonly subscription = computed(() => this.subResource.value() ?? null);
  protected readonly invoices = computed(() => this.invoicesResource.value() ?? []);

  protected async cancelSubscription(): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.billingApi.cancelMySubscription());
      this.feedbackTone.set('info');
      this.feedback.set('Підписку буде скасовано в кінці оплаченого періоду.');
      this.subResource.reload();
    } finally {
      this.busy.set(false);
    }
  }

  protected async resumeSubscription(): Promise<void> {
    this.busy.set(true);
    try {
      await firstValueFrom(this.billingApi.resumeMySubscription());
      this.feedbackTone.set('success');
      this.feedback.set('Автоматичне поновлення підписки відновлено.');
      this.subResource.reload();
    } finally {
      this.busy.set(false);
    }
  }

  protected async downloadPdf(inv: InvoiceDto): Promise<void> {
    const blob = await firstValueFrom(this.billingApi.downloadInvoicePdf(inv.id));
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${inv.invoiceNumber}.pdf`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
