import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../../../core/api/api-config';
import { API_ROUTES } from '../../../core/constants/app.constants';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiStateBox } from '../../../shared/ui';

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
  imports: [DatePipe, TranslatePipe, UiAlert, UiBadge, UiButton, UiStateBox],
  template: `
    <div class="space-y-5">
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
                  <span class="text-sm font-extrabold text-[var(--color-text-primary)]">
                    💻 {{ session.deviceSummary }}
                  </span>
                  @if (session.isCurrent) {
                    <ll-badge tone="success">{{ 'security.currentSession' | t }}</ll-badge>
                  }
                </div>
                <div class="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-[var(--color-text-secondary)]">
                  @if (session.maskedIp) {
                    <span>IP: {{ session.maskedIp }}</span>
                  }
                  <span>{{ 'security.lastActive' | t }}: {{ session.lastActiveAtUtc | date : 'short' }}</span>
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
    </div>
  `,
})
export class ProfileSecurityTab implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  protected readonly loading = signal(true);
  protected readonly sessions = signal<readonly UserSessionItem[]>([]);
  protected readonly revokingId = signal<string | null>(null);
  protected readonly revokingAll = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void {
    void this.loadSessions();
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
