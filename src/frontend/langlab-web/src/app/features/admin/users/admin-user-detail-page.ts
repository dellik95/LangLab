import { PendingRows } from '../pending-rows';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../core/session/session.store';
import { UiAlert, UiBadge, UiButton, UiCard, UiConfirmDialog, UiIcon, UiLink, UiPageHeader, UiStateBox } from '../../../shared/ui';
import { UserAvatar } from '../../../shared/ui/shell';
import {
  AdminUserDetailDto,
  AdminUsersApiService,
} from './admin-users-api.service';

@Component({
  selector: 'll-admin-user-detail-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiLink,
    UiPageHeader,
    UiStateBox,
    UserAvatar,
  ],
  template: `
    <section class="space-y-6 pb-8">
      <div class="flex items-center gap-3">
        <ll-link to="/admin/users" variant="secondary" size="sm">
          ← {{ 'nav.adminUsers' | t }}
        </ll-link>
      </div>

      @if (loading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (error(); as err) {
        <ll-alert tone="error" [message]="err" [traceId]="traceId()" />
      } @else if (detail(); as u) {
        <ll-page-header [title]="u.displayName" [subtitle]="u.email">
          <ll-user-avatar headerIcon [name]="u.displayName" size="sm" />
          <div headerActions class="flex flex-wrap items-center gap-2">
            <ll-badge [tone]="u.status === 'Active' ? 'success' : u.status === 'Blocked' ? 'danger' : 'warning'">
              {{ statusLabelKey(u.status) | t }}
            </ll-badge>
            <ll-badge tone="primary">{{ u.planCode.toUpperCase() }}</ll-badge>
            <ll-button variant="secondary" size="sm" (clicked)="loadDetail()">
              <ll-icon name="refresh" [size]="14" />
              {{ 'common.refresh' | t }}
            </ll-button>
          </div>
        </ll-page-header>

        <ll-alert tone="info" [message]="'admin.piiAuditLoggedNotice' | t" />

        @if (notice(); as msg) {
          <ll-alert tone="success" [message]="msg | t" />
        }

        <div class="grid gap-6 lg:grid-cols-2">
          <!-- Profile & Language Profiles -->
          <ll-card padding="lg">
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
                {{ 'admin.userProfileCardTitle' | t }}
              </h2>
              <dl class="grid grid-cols-2 gap-3 text-xs sm:text-sm">
                <div>
                  <dt class="text-[var(--color-text-secondary)]">{{ 'controls.uiLocale' | t }}</dt>
                  <dd class="font-bold text-[var(--color-text-primary)]">{{ u.uiLocale }}</dd>
                </div>
                <div>
                  <dt class="text-[var(--color-text-secondary)]">{{ 'controls.timezone' | t }}</dt>
                  <dd class="font-bold text-[var(--color-text-primary)]">{{ u.timezone }}</dd>
                </div>
                <div>
                  <dt class="text-[var(--color-text-secondary)]">{{ 'controls.target' | t }}</dt>
                  <dd class="font-bold text-[var(--color-text-primary)]">{{ u.activeTargetLanguage }}</dd>
                </div>
                <div>
                  <dt class="text-[var(--color-text-secondary)]">{{ 'controls.created' | t }}</dt>
                  <dd class="font-bold text-[var(--color-text-primary)]">
                    @if (isValidDate(u.createdAtUtc)) {
                      {{ u.createdAtUtc | date : 'medium' : undefined : formatLocale() }}
                    } @else {
                      —
                    }
                  </dd>
                </div>
              </dl>

              @if (u.languageProfiles.length > 0) {
                <div class="space-y-2 pt-2 border-t border-[var(--color-border)]">
                  <h3 class="text-xs font-bold uppercase tracking-wider text-[var(--color-text-secondary)]">
                    {{ 'admin.userLanguagesHeading' | t }}
                  </h3>
                  <div class="space-y-2">
                    @for (lp of u.languageProfiles; track lp.targetLanguage) {
                      <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3 py-2 text-xs">
                        <span class="font-extrabold uppercase">{{ lp.targetLanguage }}</span>
                        <ll-badge tone="primary">{{ lp.levelCode ?? '—' }}</ll-badge>
                        <span class="text-[var(--color-text-secondary)]">
                          {{ lp.dailyGoalPoints }} {{ 'onboarding.pointsSuffix' | t }} · {{ onboardingStepKey(lp.onboardingStep) | t }}
                        </span>
                      </div>
                    }
                  </div>
                </div>
              }
            </div>
          </ll-card>

          <!-- Scoped Roles -->
          <ll-card padding="lg">
            <div class="space-y-4">
              <div class="flex items-center justify-between">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.scopedRolesTitle' | t }}
                </h2>
                <ll-link to="/admin/roles" variant="secondary" size="sm">
                  {{ 'nav.adminRoles' | t }} →
                </ll-link>
              </div>

              <div class="space-y-2">
                @for (role of u.scopedRoles; track role.id) {
                  <div class="flex items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3.5 py-2.5 text-xs">
                    <div class="flex flex-wrap items-center gap-2">
                      <ll-badge tone="primary">{{ role.roleCode }}</ll-badge>
                      <span class="font-semibold text-[var(--color-text-primary)]">
                        {{ role.scopeType }}{{ role.scopeId ? ': ' + role.scopeId : '' }}
                      </span>
                    </div>
                    @if (sessionStore.isAdmin() && role.roleCode !== 'Student') {
                      <button
                        type="button"
                        [disabled]="pending.has(role.id) || isSelfAdminRole(u.id, role.roleCode)"
                        (click)="roleToRevoke.set(role.id)"
                        class="text-xs font-bold text-[var(--color-danger)] hover:underline cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed disabled:no-underline"
                      >
                        {{ 'security.revokeBtn' | t }}
                      </button>
                    }
                  </div>
                }
              </div>
            </div>
          </ll-card>
        </div>

        <!-- Active Sessions -->
        <ll-card padding="lg">
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-3">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="cpu" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'security.sessionsTitle' | t }} ({{ u.activeSessions.length }})
              </h2>
              <ll-button
                variant="danger"
                size="sm"
                [loading]="revoking()"
                [disabled]="u.activeSessions.length === 0"
                (clicked)="confirmRevokeSessionsOpen.set(true)"
              >
                {{ 'admin.revokeAllUserSessionsBtn' | t }}
              </ll-button>
            </div>

            @if (u.activeSessions.length === 0) {
              <p class="text-xs text-[var(--color-text-secondary)]">{{ 'security.noActiveSessions' | t }}</p>
            } @else {
              <div class="overflow-x-auto">
                <table class="w-full text-left text-xs sm:text-sm">
                  <caption class="sr-only">{{ 'security.sessionsTitle' | t }}</caption>
                  <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                    <tr>
                      <th scope="col" class="py-2 pr-4">{{ 'controls.device' | t }}</th>
                      <th scope="col" class="py-2 pr-4">IP</th>
                      <th scope="col" class="py-2 pr-4">{{ 'security.lastActive' | t }}</th>
                      <th scope="col" class="py-2">{{ 'controls.expires' | t }}</th>
                    </tr>
                  </thead>
                  <tbody class="divide-y divide-[var(--color-border)]">
                    @for (s of u.activeSessions; track s.sessionId) {
                      <tr>
                        <td class="py-2.5 pr-4 font-semibold">{{ s.deviceSummary }}</td>
                        <td class="py-2.5 pr-4 font-mono text-xs">{{ s.maskedIp ?? '—' }}</td>
                        <td class="py-2.5 pr-4">{{ s.lastActiveAtUtc | date : 'short' : undefined : formatLocale() }}</td>
                        <td class="py-2.5">{{ s.expiresAtUtc | date : 'short' : undefined : formatLocale() }}</td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            }
          </div>
        </ll-card>

        <!-- Audit Log Trail -->
        <ll-card padding="lg">
          <div class="space-y-4">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="file-text" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.auditTrailTitle' | t }}
            </h2>

            <div class="overflow-x-auto">
              <table class="w-full text-left text-xs">
                <caption class="sr-only">{{ 'admin.auditTrailTitle' | t }}</caption>
                <thead class="border-b border-[var(--color-border)] uppercase text-[var(--color-text-secondary)]">
                  <tr>
                    <th scope="col" class="py-2 pr-4">{{ 'controls.action' | t }}</th>
                    <th scope="col" class="py-2 pr-4">{{ 'controls.actor' | t }}</th>
                    <th scope="col" class="py-2 pr-4">{{ 'controls.trace' | t }}</th>
                    <th scope="col" class="py-2">{{ 'controls.timestamp' | t }}</th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-[var(--color-border)]">
                  @for (log of u.recentAuditLogs; track log.id) {
                    <tr>
                      <td class="py-2.5 pr-4 font-bold">
                        <ll-badge tone="neutral">{{ log.action }}</ll-badge>
                      </td>
                      <td class="py-2.5 pr-4">{{ log.actorEmail ?? 'system' }}</td>
                      <td class="py-2.5 pr-4 font-mono text-[11px] text-[var(--color-text-secondary)]">{{ log.traceId }}</td>
                      <td class="py-2.5">{{ log.createdAtUtc | date : 'medium' : undefined : formatLocale() }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          </div>
        </ll-card>
      }

      <ll-confirm-dialog
        [open]="confirmRevokeSessionsOpen()"
        [title]="'admin.confirmActionTitle' | t"
        [message]="'editor.revokeSessions' | t"
        [confirmLabel]="'admin.revokeAllUserSessionsBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [destructive]="true"
        [loading]="revoking()"
        (confirmed)="onRevokeAllSessions()"
        (cancelled)="confirmRevokeSessionsOpen.set(false)"
      />

      <ll-confirm-dialog
        [open]="roleToRevoke() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="'editor.revokeRole' | t"
        [confirmLabel]="'security.revokeBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [destructive]="true"
        [loading]="roleToRevoke() !== null && pending.has(roleToRevoke()!)"
        (confirmed)="onRevokeRole()"
        (cancelled)="roleToRevoke.set(null)"
      />
    </section>
  `,
})
export class AdminUserDetailPage implements OnInit {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AdminUsersApiService);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly loading = signal(true);
  protected readonly pending = new PendingRows();
  protected readonly revoking = signal(false);
  protected readonly confirmRevokeSessionsOpen = signal(false);
  protected readonly roleToRevoke = signal<string | null>(null);
  protected readonly detail = signal<AdminUserDetailDto | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  private userId = '';

  async ngOnInit(): Promise<void> {
    this.userId = this.route.snapshot.paramMap.get('id') ?? '';
    if (this.userId) {
      await this.loadDetail();
    } else {
      this.loading.set(false);
    }
  }

  protected async loadDetail(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const data = await firstValueFrom(this.api.getUserDetail(this.userId));
      this.detail.set(data);
    } catch (err: unknown) {
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      } else {
        this.error.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected async onRevokeAllSessions(): Promise<void> {
    if (this.revoking()) return;
    this.revoking.set(true);
    this.notice.set(null);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.revokeUserSessions(this.userId));
      this.confirmRevokeSessionsOpen.set(false);
      this.notice.set('admin.userSessionsRevokedNotice');
      await this.loadDetail();
    } catch (err: unknown) {
      this.confirmRevokeSessionsOpen.set(false);
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      } else {
        this.error.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.revoking.set(false);
    }
  }

  protected isValidDate(iso: string | null | undefined): boolean {
    if (!iso) return false;
    const parsed = new Date(iso);
    return !Number.isNaN(parsed.getTime()) && parsed.getUTCFullYear() >= 2000;
  }

  protected isSelfAdminRole(userId: string, roleCode: string): boolean {
    return this.sessionStore.user()?.id === userId && roleCode === 'Administrator';
  }

  protected statusLabelKey(status: string): string {
    if (status === 'Active') return 'admin.userActive';
    if (status === 'Blocked') return 'admin.userBlocked';
    return 'admin.userPending';
  }

  protected onboardingStepKey(step: string): string {
    if (step === 'Completed') return 'admin.onboardingCompleted';
    if (step === 'NotStarted') return 'admin.onboardingNotStarted';
    return 'admin.onboardingInProgress';
  }

  protected async onRevokeRole(): Promise<void> {
    const assignmentId = this.roleToRevoke();
    if (!assignmentId || this.pending.has(assignmentId)) return;
    this.pending.start(assignmentId);
    this.notice.set(null);
    this.error.set(null);
    try {
      await firstValueFrom(this.api.revokeScopedRole(this.userId, assignmentId));
      this.roleToRevoke.set(null);
      this.notice.set('admin.scopedRoleRevokedNotice');
      await this.loadDetail();
    } catch (err: unknown) {
      this.roleToRevoke.set(null);
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      } else {
        this.error.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.pending.finish(assignmentId);
    }
  }
}
