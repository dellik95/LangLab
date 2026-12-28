import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionCoordinator } from '../../../core/session/session-coordinator.service';
import { sanitizeLocalReturnUrl, SessionStore } from '../../../core/session/session.store';
import { UiAlert, UiCard, UiStateBox } from '../../../shared/ui';

@Component({
  selector: 'll-oidc-callback-page',
  imports: [RouterLink, TranslatePipe, UiAlert, UiCard, UiStateBox],
  template: `
    <section class="max-w-md mx-auto px-4 py-16">
      <ll-card>
        @if (error(); as err) {
          <div class="space-y-4">
            <ll-alert tone="error" [message]="err" />
            <a routerLink="/auth/login" class="inline-flex text-sm font-bold text-[var(--color-primary)] hover:underline">
              ← {{ 'nav.login' | t }}
            </a>
          </div>
        } @else {
          <ll-state-box kind="loading" [title]="'common.loading' | t" />
        }
      </ll-card>
    </section>
  `,
})
export class OidcCallbackPage implements OnInit {
  private readonly coordinator = inject(SessionCoordinator);
  private readonly sessionStore = inject(SessionStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly error = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    const restored = await this.coordinator.tryRestoreSession();
    if (!restored) {
      this.error.set('Google sign-in session could not be restored. Please try again.');
      return;
    }

    const rawReturn = this.route.snapshot.queryParamMap.get('returnUrl');
    const defaultDest = this.sessionStore.isStaff()
      ? '/admin'
      : this.sessionStore.user()?.onboardingCompleted
        ? '/app'
        : '/app/onboarding';
    const dest = sanitizeLocalReturnUrl(rawReturn, defaultDest);
    await this.router.navigateByUrl(dest);
  }
}
