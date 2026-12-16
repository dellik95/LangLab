import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { MfaApiService, MfaEnrollSetupDto, MfaStatusDto } from '../../../core/auth/mfa-api.service';
import { ExternalLoginsApiService, ExternalLoginDto } from '../../../core/auth/external-logins-api.service';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiField,
  UiIcon,
  UiInput,
  UiStateBox,
} from '../../../shared/ui';

export interface UserSessionItem {
  readonly sessionId: string;
  readonly familyId: string;
  readonly deviceSummary: string;
  readonly maskedIp: string | null;
  readonly createdAtUtc: string;
  readonly lastActiveAtUtc: string;
  readonly expiresAtUtc: string;
  readonly isCurrent: boolean;
}

@Component({
  selector: 'll-profile-security-tab',
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiField, UiIcon, UiInput, UiStateBox],
  template: `
    <div class="space-y-8">
      <!-- 1. TOTP MFA 2FA Section (#94 [SEC1]) -->
      <section class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-5 space-y-4">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="space-y-1">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.mfaTitle' | t }}
            </h2>
            <p class="text-xs text-[var(--color-text-secondary)]">
              {{ 'm4.mfaSubtitle' | t }}
            </p>
          </div>
          <ll-badge [tone]="mfaStatus()?.isEnabled ? 'success' : 'neutral'" [dot]="true">
            {{ (mfaStatus()?.isEnabled ? 'm4.mfaEnabledBadge' : 'm4.mfaDisabledBadge') | t }}
          </ll-badge>
        </div>

        @if (mfaMessage(); as msg) {
          <ll-alert [tone]="mfaTone()" [message]="msg" />
        }

        @if (!mfaStatus()?.isEnabled) {
          @if (!enrollSetup()) {
            <div class="flex flex-wrap items-end gap-2">
              <div class="flex-1 min-w-[200px]">
                <ll-field [label]="'m4.currentPasswordLabel' | t" fieldId="mfa-enroll-pass">
                  <ll-input inputId="mfa-enroll-pass" size="sm" type="password" [(value)]="mfaPassword" />
                </ll-field>
              </div>
              <ll-button size="sm" variant="primary" [loading]="mfaBusy()" [disabled]="!mfaPassword()" (clicked)="beginMfaEnroll()">
                <ll-icon name="key" [size]="14" />
                {{ 'm4.mfaBeginEnrollBtn' | t }}
              </ll-button>
            </div>
          } @else {
            <div class="rounded-xl border border-[var(--color-primary)]/30 bg-[var(--color-surface-card)] p-4 space-y-3 text-xs">
              <div class="font-bold text-[var(--color-text-primary)]">{{ 'm4.mfaSecretStepLabel' | t }}</div>
              <div class="font-mono break-all rounded-lg bg-[var(--color-surface-canvas)] p-2.5 border border-[var(--color-border)] text-[var(--color-primary)]">
                {{ enrollSetup()!.secretBase32 }}
              </div>
              <div class="font-mono break-all text-[11px] text-[var(--color-text-muted)]">
                {{ enrollSetup()!.otpAuthUri }}
              </div>
              <div class="flex flex-wrap items-end gap-2 pt-1">
                <div class="w-48">
                  <ll-field [label]="'m4.totpCodeLabel' | t" fieldId="mfa-totp-code">
                    <ll-input inputId="mfa-totp-code" size="sm" [(value)]="totpCode" placeholder="123456" />
                  </ll-field>
                </div>
                <ll-button size="sm" variant="primary" [loading]="mfaBusy()" [disabled]="totpCode().trim().length < 6" (clicked)="confirmMfaEnroll()">
                  <ll-icon name="check" [size]="14" />
                  {{ 'm4.mfaConfirmBtn' | t }}
                </ll-button>
              </div>
            </div>
          }
        } @else {
          <div class="space-y-3">
            <div class="text-xs text-[var(--color-text-secondary)]">
              {{ 'm4.mfaRecoveryRemaining' | t }}: <strong class="text-[var(--color-text-primary)]">{{ mfaStatus()!.remainingRecoveryCodes }}</strong>
            </div>
            <div class="flex flex-wrap items-end gap-2">
              <div class="flex-1 min-w-[200px]">
                <ll-field [label]="'m4.currentPasswordLabel' | t" fieldId="mfa-disable-pass">
                  <ll-input inputId="mfa-disable-pass" size="sm" type="password" [(value)]="mfaPassword" />
                </ll-field>
              </div>
              <ll-button size="sm" variant="danger" [loading]="mfaBusy()" [disabled]="!mfaPassword()" (clicked)="disableMfa()">
                {{ 'm4.mfaDisableBtn' | t }}
              </ll-button>
            </div>
          </div>
        }

        @if (freshRecoveryCodes().length > 0) {
          <div class="rounded-xl border border-[var(--color-warning)]/40 bg-[var(--color-surface-card)] p-4 space-y-2">
            <div class="text-xs font-extrabold text-[var(--color-text-primary)]">
              {{ 'm4.mfaRecoveryCodesTitle' | t }}
            </div>
            <div class="grid grid-cols-2 sm:grid-cols-5 gap-2 font-mono text-xs">
              @for (code of freshRecoveryCodes(); track code) {
                <span class="rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2 py-1 text-center font-bold">
                  {{ code }}
                </span>
              }
            </div>
          </div>
        }
      </section>

      <!-- 2. External OIDC Accounts (#94 [SEC1]) -->
      <section class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-5 space-y-4">
        <div class="space-y-1">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="globe" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.oidcAccountsTitle' | t }}
          </h2>
          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'm4.oidcAccountsSubtitle' | t }}
          </p>
        </div>

        <div class="flex flex-wrap items-center gap-2">
          <ll-button size="sm" variant="secondary" [loading]="mfaBusy()" (clicked)="linkOidcProvider('google')">
            <ll-icon name="plus" [size]="14" />
            Google
          </ll-button>
          <ll-button size="sm" variant="secondary" [loading]="mfaBusy()" (clicked)="linkOidcProvider('microsoft')">
            <ll-icon name="plus" [size]="14" />
            Microsoft
          </ll-button>
          <ll-button size="sm" variant="ghost" [loading]="mfaBusy()" (clicked)="linkOidcProvider('apple')">
            <ll-icon name="lock" [size]="14" />
            {{ 'controls.flagged' | t }}
          </ll-button>
        </div>

        <div class="space-y-2">
          @for (acc of externalLogins(); track acc.id) {
            <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2.5 text-xs">
              <div class="flex items-center gap-2">
                <ll-badge tone="primary">{{ acc.provider.toUpperCase() }}</ll-badge>
                <span class="font-semibold text-[var(--color-text-primary)]">{{ acc.email }}</span>
                <span class="text-[var(--color-text-muted)]">{{ acc.linkedAtUtc | date: 'shortDate' : undefined : formatLocale() }}</span>
              </div>
              <ll-button size="sm" variant="ghost" [disabled]="mfaBusy()" (clicked)="unlinkExternal(acc.id)">
                <ll-icon name="trash" [size]="13" />
              </ll-button>
            </div>
          } @empty {
            <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
          }
        </div>
      </section>

      <!-- 3. Active Sessions -->
      <section class="space-y-4">
        <div class="flex flex-wrap items-start justify-between gap-3">
          <div class="space-y-1">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
              {{ 'security.sessionsTitle' | t }}
            </h2>
            <p class="text-xs sm:text-sm text-[var(--color-text-secondary)]">
              {{ 'security.sessionsSubtitle' | t }}
            </p>
          </div>

          @if (sessions().length > 1) {
            <ll-button
              variant="secondary"
              size="sm"
              [loading]="revokingAll()"
              (clicked)="onRevokeOtherSessions()"
            >
              {{ 'security.revokeOtherSessions' | t }}
            </ll-button>
          }
        </div>

        @if (notice(); as msg) {
          <ll-alert tone="success" [message]="msg | t" />
        }
        @if (error(); as err) {
          <ll-alert tone="error" [message]="err | t" />
        }

        @if (loading()) {
          <ll-state-box kind="loading" [title]="'common.loading' | t" />
        } @else if (sessions().length === 0) {
          <ll-state-box kind="empty" [title]="'security.noActiveSessions' | t" />
        } @else {
          <ul class="space-y-3" [attr.aria-label]="'security.sessionsTitle' | t">
            @for (session of sessions(); track session.sessionId) {
              <li class="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4">
                <div class="space-y-1 min-w-0">
                  <div class="flex flex-wrap items-center gap-2">
                    <span class="inline-flex items-center gap-1.5 text-sm font-extrabold text-[var(--color-text-primary)]">
                      <ll-icon name="terminal" [size]="15" class="text-[var(--color-primary)]" />
                      {{ session.deviceSummary }}
                    </span>
                    @if (session.isCurrent) {
                      <ll-badge tone="success">{{ 'security.currentSession' | t }}</ll-badge>
                    }
                  </div>
                  <div class="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-[var(--color-text-secondary)]">
                    @if (session.maskedIp) {
                      <span>IP: {{ session.maskedIp }}</span>
                    }
                    <span>{{ 'security.lastActive' | t }}: {{ session.lastActiveAtUtc | date : 'short' : undefined : formatLocale() }}</span>
                  </div>
                </div>

                @if (!session.isCurrent) {
                  <ll-button
                    variant="danger"
                    size="sm"
                    [loading]="revokingId() === session.sessionId"
                    (clicked)="onRevokeOne(session.sessionId)"
                  >
                    {{ 'security.revokeBtn' | t }}
                  </ll-button>
                }
              </li>
            }
          </ul>
        }
      </section>
    </div>
  `,
})
export class ProfileSecurityTab implements OnInit {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly mfaApi = inject(MfaApiService);
  private readonly externalLoginsApi = inject(ExternalLoginsApiService);

  protected readonly loading = signal(true);
  protected readonly sessions = signal<readonly UserSessionItem[]>([]);
  protected readonly revokingId = signal<string | null>(null);
  protected readonly revokingAll = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  protected readonly mfaStatus = signal<MfaStatusDto | null>(null);
  protected readonly enrollSetup = signal<MfaEnrollSetupDto | null>(null);
  protected readonly freshRecoveryCodes = signal<readonly string[]>([]);
  protected readonly externalLogins = signal<readonly ExternalLoginDto[]>([]);
  protected readonly mfaPassword = signal('');
  protected readonly totpCode = signal('');
  protected readonly mfaBusy = signal(false);
  protected readonly mfaMessage = signal<string | null>(null);
  protected readonly mfaTone = signal<'success' | 'error' | 'info'>('info');

  ngOnInit(): void {
    void this.loadSessions();
    void this.loadSecurityState();
  }

  private async loadSecurityState(): Promise<void> {
    try {
      const [status, logins] = await Promise.all([
        firstValueFrom(this.mfaApi.getMfaStatus()),
        firstValueFrom(this.externalLoginsApi.listExternalLogins()),
      ]);
      this.mfaStatus.set(status);
      this.externalLogins.set(logins);
    } catch {
      // ignore initial load error
    }
  }

  protected async beginMfaEnroll(): Promise<void> {
    this.mfaBusy.set(true);
    this.mfaMessage.set(null);
    try {
      const setup = await firstValueFrom(this.mfaApi.beginMfaEnroll(this.mfaPassword()));
      this.enrollSetup.set(setup);
      this.mfaPassword.set('');
      this.mfaTone.set('info');
      this.mfaMessage.set(this.i18n.translate('notices.secret'));
    } catch (err: unknown) {
      this.showMfaError(err);
    } finally {
      this.mfaBusy.set(false);
    }
  }

  protected async confirmMfaEnroll(): Promise<void> {
    this.mfaBusy.set(true);
    this.mfaMessage.set(null);
    try {
      const res = await firstValueFrom(this.mfaApi.confirmMfaEnroll(this.totpCode().trim()));
      this.freshRecoveryCodes.set(res.recoveryCodes);
      this.enrollSetup.set(null);
      this.totpCode.set('');
      await this.loadSecurityState();
      this.mfaTone.set('success');
      this.mfaMessage.set(this.i18n.translate('notices.mfaOn'));
    } catch (err: unknown) {
      this.showMfaError(err);
    } finally {
      this.mfaBusy.set(false);
    }
  }

  protected async disableMfa(): Promise<void> {
    this.mfaBusy.set(true);
    this.mfaMessage.set(null);
    try {
      const status = await firstValueFrom(this.mfaApi.disableMfa(this.mfaPassword()));
      this.mfaStatus.set(status);
      this.freshRecoveryCodes.set([]);
      this.mfaPassword.set('');
      this.mfaTone.set('success');
      this.mfaMessage.set(this.i18n.translate('notices.mfaOff'));
    } catch (err: unknown) {
      this.showMfaError(err);
    } finally {
      this.mfaBusy.set(false);
    }
  }

  protected async linkOidcProvider(provider: string): Promise<void> {
    this.mfaBusy.set(true);
    this.mfaMessage.set(null);
    try {
      const start = await firstValueFrom(this.externalLoginsApi.startOidc(provider));
      this.mfaTone.set('info');
      this.mfaMessage.set(this.i18n.translate('notices.oidc', { provider: start.provider.toUpperCase() }));
    } catch (err: unknown) {
      this.showMfaError(err);
    } finally {
      this.mfaBusy.set(false);
    }
  }

  protected async unlinkExternal(id: string): Promise<void> {
    this.mfaBusy.set(true);
    try {
      await firstValueFrom(this.externalLoginsApi.unlinkExternalLogin(id));
      await this.loadSecurityState();
    } catch (err: unknown) {
      this.showMfaError(err);
    } finally {
      this.mfaBusy.set(false);
    }
  }

  private showMfaError(err: unknown): void {
    const httpErr = err as { detail?: string; error?: { detail?: string }; message?: string };
    this.mfaTone.set('error');
    this.mfaMessage.set(httpErr?.detail ?? httpErr?.error?.detail ?? httpErr?.message ?? 'Security operation failed.');
  }

  protected async loadSessions(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const list = await firstValueFrom(
        this.http.get<readonly UserSessionItem[]>(
          buildApiUrl(this.apiBaseUrl, API_ROUTES.meSessions),
        ),
      );
      this.sessions.set(list);
    } catch {
      this.error.set('common.errorGeneric');
    } finally {
      this.loading.set(false);
    }
  }

  protected async onRevokeOne(sessionId: string): Promise<void> {
    this.revokingId.set(sessionId);
    this.notice.set(null);
    this.error.set(null);
    try {
      await firstValueFrom(
        this.http.delete(
          buildApiUrl(this.apiBaseUrl, `${API_ROUTES.meSessions}/${encodeURIComponent(sessionId)}`),
        ),
      );
      this.sessions.update((list) => list.filter((s) => s.sessionId !== sessionId));
      this.notice.set('security.sessionRevoked');
    } catch {
      this.error.set('common.errorGeneric');
    } finally {
      this.revokingId.set(null);
    }
  }

  protected async onRevokeOtherSessions(): Promise<void> {
    this.revokingAll.set(true);
    this.notice.set(null);
    this.error.set(null);
    try {
      await firstValueFrom(
        this.http.post(
          buildApiUrl(this.apiBaseUrl, `${API_ROUTES.meSessions}/revoke-all`),
          { revokeCurrentToo: false },
        ),
      );
      await this.loadSessions();
      this.notice.set('security.allOtherRevoked');
    } catch {
      this.error.set('common.errorGeneric');
    } finally {
      this.revokingAll.set(false);
    }
  }
}
