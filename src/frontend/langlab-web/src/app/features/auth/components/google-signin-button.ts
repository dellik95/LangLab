import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, input, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert } from '../../../shared/ui';

interface OidcProviderAvailabilityDto {
  readonly provider: string;
  readonly enabledByFlag: boolean;
  readonly configured: boolean;
  readonly ready: boolean;
}

interface OidcProvidersResponseDto {
  readonly google: OidcProviderAvailabilityDto;
}

@Component({
  selector: 'll-google-signin-button',
  imports: [TranslatePipe, UiAlert],
  template: `
    @if (visible()) {
      <div class="space-y-2.5">
        <div class="relative flex items-center py-1">
          <div class="flex-1 border-t border-[var(--color-border)]"></div>
          <span class="px-3 text-xs font-medium text-[var(--color-text-muted)]">
            {{ 'auth.orContinueWith' | t }}
          </span>
          <div class="flex-1 border-t border-[var(--color-border)]"></div>
        </div>

        <button
          type="button"
          (click)="onClickGoogle()"
          class="inline-flex w-full items-center justify-center gap-2.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-4 py-2.5 text-sm font-semibold text-[var(--color-text-primary)] shadow-2xs hover:border-[var(--color-primary)] hover:bg-[var(--color-surface-canvas)] transition-colors cursor-pointer"
        >
          <svg width="18" height="18" viewBox="0 0 24 24" aria-hidden="true">
            <path fill="#4285F4" d="M23.49 12.27c0-.79-.07-1.54-.2-2.27H12v4.51h6.47c-.29 1.48-1.14 2.73-2.4 3.58v3h3.86c2.26-2.09 3.56-5.17 3.56-8.82z"/>
            <path fill="#34A853" d="M12 24c3.24 0 5.95-1.08 7.93-2.91l-3.86-3c-1.08.72-2.45 1.16-4.07 1.16-3.13 0-5.78-2.11-6.73-4.96H1.29v3.09C3.26 21.3 7.31 24 12 24z"/>
            <path fill="#FBBC05" d="M5.27 14.29c-.25-.72-.38-1.49-.38-2.29s.14-1.57.38-2.29V6.62H1.29C.47 8.24 0 10.06 0 12s.47 3.76 1.29 5.38l3.98-3.09z"/>
            <path fill="#EA4335" d="M12 4.75c1.77 0 3.35.61 4.6 1.8l3.42-3.42C17.95 1.19 15.24 0 12 0 7.31 0 3.26 2.7 1.29 6.62l3.98 3.09c.95-2.85 3.6-4.96 6.73-4.96z"/>
          </svg>
          <span>{{ (mode() === 'register' ? 'auth.signUpWithGoogle' : 'auth.signInWithGoogle') | t }}</span>
        </button>

        @if (notConfiguredNotice()) {
          <ll-alert tone="info" [message]="'auth.googleNotConfigured' | t" />
        }
      </div>
    }
  `,
})
export class GoogleSignInButton implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  readonly mode = input<'login' | 'register'>('login');
  readonly returnUrl = input<string | null>(null);

  private readonly googleStatus = signal<OidcProviderAvailabilityDto | null>(null);
  protected readonly notConfiguredNotice = signal(false);

  protected readonly visible = computed(() => {
    const s = this.googleStatus();
    return s === null ? true : s.enabledByFlag;
  });

  async ngOnInit(): Promise<void> {
    try {
      const res = await firstValueFrom(
        this.http.get<OidcProvidersResponseDto>(buildApiUrl(this.apiBaseUrl, '/api/auth/oidc/providers')),
      );
      this.googleStatus.set(res.google);
    } catch {
      // Keep button visible; backend handles graceful redirect if unconfigured
    }
  }

  protected onClickGoogle(): void {
    const status = this.googleStatus();
    if (status && !status.configured) {
      this.notConfiguredNotice.set(true);
      return;
    }

    const ret = this.returnUrl();
    const qs = new URLSearchParams({ flow: 'login' });
    if (ret && ret.startsWith('/') && !ret.startsWith('//')) {
      qs.set('returnUrl', ret);
    }
    window.location.href = buildApiUrl(this.apiBaseUrl, `/api/auth/oidc/google/authorize?${qs.toString()}`);
  }
}
