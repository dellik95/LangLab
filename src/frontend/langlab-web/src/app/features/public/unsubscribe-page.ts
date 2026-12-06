import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { BillingApiService } from '../../core/billing/billing-api.service';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { UiAlert, UiCard, UiIcon, UiStateBox } from '../../shared/ui';

@Component({
  selector: 'll-unsubscribe-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiCard, UiIcon, UiStateBox],
  template: `
    <section class="max-w-lg mx-auto px-4 py-16">
      <ll-card>
        @if (loading()) {
          <ll-state-box kind="loading" [title]="'common.loading' | t" />
        } @else if (unsubscribed()) {
          <div class="text-center space-y-4 py-4">
            <span class="mx-auto inline-flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--color-success)]/15 text-[var(--color-success)]">
              <ll-icon name="mail" [size]="26" />
            </span>
            <h1 class="text-2xl font-extrabold text-[var(--color-text-primary)]">
              {{ 'reminders.unsubscribedTitle' | t }}
            </h1>
            <p class="text-sm text-[var(--color-text-secondary)]">
              {{ 'reminders.unsubscribedDesc' | t }}
            </p>
            <a routerLink="/" class="inline-flex text-sm font-bold text-[var(--color-primary)] hover:underline">
              ← {{ 'nav.home' | t }}
            </a>
          </div>
        } @else {
          <div class="space-y-4">
            <ll-alert tone="error" [message]="error() || ('common.errorGeneric' | t)" />
            <a routerLink="/" class="inline-flex text-sm font-bold text-[var(--color-primary)] hover:underline">
              ← {{ 'nav.home' | t }}
            </a>
          </div>
        }
      </ll-card>
    </section>
  `,
})
export class UnsubscribePage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(BillingApiService);

  protected readonly loading = signal(true);
  protected readonly unsubscribed = signal(false);
  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const token = this.route.snapshot.queryParamMap.get('token');
    if (!token) {
      this.error.set('Missing unsubscribe token.');
      this.loading.set(false);
      return;
    }

    try {
      await firstValueFrom(this.api.unsubscribeOneClick(token));
      this.unsubscribed.set(true);
    } catch (err: unknown) {
      const httpErr = err as { error?: { detail?: string }; message?: string };
      this.error.set(httpErr?.error?.detail ?? httpErr?.message ?? 'Invalid or expired token.');
    } finally {
      this.loading.set(false);
    }
  }
}
