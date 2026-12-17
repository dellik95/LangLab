import { rxResource } from '@angular/core/rxjs-interop';
import { BillingAccess, coversSubscription, grantsAccess } from '../../../core/billing/billing-access';
import { InvoiceDownload } from '../../../core/billing/invoice-download';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom, switchMap, of } from 'rxjs';
import { BillingApiService, SUBSCRIPTION_STATUS } from '../../../core/billing/billing-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../core/session/session.store';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon } from '../../../shared/ui';

@Component({
  selector: 'll-profile-billing-tab',
  imports: [DatePipe, DecimalPipe, RouterLink, TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon],
  template: `
    <div class="space-y-5">
      @if (download.failed()) {
        <ll-alert tone="error" [message]="'billing.invoiceDownloadError' | t" />
      }
      @if (portalError()) {
        <ll-alert tone="error" [message]="'billing.portalError' | t" />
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
            @if (subResource.error() || syncPending()) {
              <ll-alert tone="info" [message]="(subResource.error() ? 'billing.checkoutFailed' : 'billing.checkoutPending') | t" />
              <ll-button [loading]="subResource.isLoading()" (clicked)="subResource.reload(); invoicesResource.reload()">
                {{ 'billing.checkAgain' | t }}
              </ll-button>
            } @else if (subResource.isLoading()) {
              <p role="status">{{ 'common.loading' | t }}</p>
            } @else if (subscription(); as sub) {
              @if (canManageSubscription()) {
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ sub.status }} · {{ sub.billingCycle }} · {{ 'billing.periodUntil' | t }}
                  <strong>{{ sub.currentPeriodEndUtc | date: 'mediumDate' : undefined : formatLocale() }}</strong>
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
            @if (canManageSubscription()) {
              <ll-button size="sm" variant="secondary" [loading]="busy()" (clicked)="openBillingPortal()">
                {{ 'billing.manageSubscription' | t }}
              </ll-button>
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
              <caption class="sr-only">{{ 'billing.invoicesTitle' | t }}</caption>
              <thead>
                <tr class="border-b border-[var(--color-border)] text-left text-[var(--color-text-secondary)]">
                  <th scope="col" class="py-2 pr-3">#</th>
                  <th scope="col" class="py-2 pr-3">{{ 'billing.invoiceKind' | t }}</th>
                  <th scope="col" class="py-2 pr-3">{{ 'admin.planColumn' | t }}</th>
                  <th scope="col" class="py-2 pr-3 text-right">{{ 'controls.vat' | t }}</th>
                  <th scope="col" class="py-2 pr-3 text-right">{{ 'controls.total' | t }}</th>
                  <th scope="col" class="py-2 pr-3">{{ 'common.status' | t }}</th>
                  <th scope="col" class="py-2 text-right">PDF</th>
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
                      {{ inv.vatRatePercent }}% (€{{ inv.vatAmountCents / 100 | number: '1.2-2' : formatLocale() }})
                    </td>
                    <td class="py-2.5 pr-3 text-right font-mono font-bold">
                      €{{ inv.totalCents / 100 | number: '1.2-2' : formatLocale() }}
                    </td>
                    <td class="py-2.5 pr-3">
                      <ll-badge [tone]="inv.status === 'Paid' ? 'success' : 'neutral'" [dot]="true">{{ inv.status }}</ll-badge>
                    </td>
                    <td class="py-2.5 text-right">
                      <ll-button size="sm" variant="secondary" [disabled]="!!download.busy()" (clicked)="download.save(inv)">
                        <ll-icon name="download" [size]="13" />
                        PDF
                      </ll-button>
                    </td>
                  </tr>
                } @empty {
                  <tr>
                    <td colspan="7" class="py-6 text-center text-[var(--color-text-muted)]">
                      @if (invoicesResource.error()) {
                        <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
                        <ll-button (clicked)="invoicesResource.reload()">{{ 'common.retry' | t }}</ll-button>
                      } @else {
                        {{ (invoicesResource.isLoading() ? 'common.loading' : 'billing.noInvoicesYet') | t }}
                      }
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
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly download = new InvoiceDownload();
  private readonly billingApi = inject(BillingApiService);
  protected readonly session = inject(SessionStore);

  protected readonly busy = signal(false);
  protected readonly portalError = signal(false);

  private readonly access = inject(BillingAccess);
  protected readonly subResource = rxResource({
    params: this.session.sessionGeneration,
    stream: () => this.billingApi.getMySubscription().pipe(switchMap(sub => {
      if (sub && grantsAccess(sub) && sub.planSyncPending === false && !coversSubscription(this.session.planCode(), sub.planCode)) {
        return this.access.refresh(sub).then(() => sub);
      }
      return of(sub);
    })),
  });
  protected readonly invoicesResource = rxResource({
    params: this.session.sessionGeneration,
    stream: () => this.billingApi.getMyInvoices(),
  });

  protected readonly subscription = computed(() => this.subResource.hasValue() ? this.subResource.value() : null);
  protected readonly invoices = computed(() => this.invoicesResource.hasValue() ? this.invoicesResource.value() : []);
  protected readonly syncPending = computed(() => {
    const sub = this.subscription();
    return sub && (sub.planSyncPending || (grantsAccess(sub) && sub.planCode && !coversSubscription(this.session.planCode(), sub.planCode)));
  });

  protected readonly canManageSubscription = computed(() => {
    const status = this.subscription()?.status;
    return status === SUBSCRIPTION_STATUS.active || status === SUBSCRIPTION_STATUS.trialing
      || status === SUBSCRIPTION_STATUS.pastDue;
  });

  protected async openBillingPortal(): Promise<void> {
    if (this.busy() || !this.canManageSubscription()) return;
    this.busy.set(true);
    this.portalError.set(false);
    try {
      const session = await firstValueFrom(this.billingApi.createPortalSession());
      this.redirectToPortal(session.url);
    } catch {
      this.portalError.set(true);
    } finally {
      this.busy.set(false);
    }
  }

  protected redirectToPortal(url: string): void {
    window.location.assign(url);
  }
}
