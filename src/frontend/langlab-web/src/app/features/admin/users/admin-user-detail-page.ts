import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, OnInit, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { BillingApiService } from '../../../core/billing/billing-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { IDENTITY_ROLES, SessionStore } from '../../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiLink,
  UiModal,
  UiPageHeader,
  UiSelect,
  type UiSelectOption,
  UiStateBox,
} from '../../../shared/ui';
import { UserAvatar } from '../../../shared/ui/shell';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { PendingRows } from '../pending-rows';
import {
  type AdminUserDetailDto,
  AdminUsersApiService,
  type GrantScopedRoleRequest,
  type UserStatusValue,
} from './admin-users-api.service';

interface PendingAccountAction {
  readonly kind: 'block' | 'unblock' | 'role';
  readonly targetRole?: string;
}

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
    UiField,
    UiIcon,
    UiInput,
    UiLink,
    UiModal,
    UiPageHeader,
    UiSelect,
    UiStateBox,
    UserAvatar,
  ],
  template: `
    <section class="space-y-6 pb-8">
      <div class="flex items-center gap-3">
        <ll-link to="/admin/users" variant="secondary" size="sm">
          <ll-icon name="arrow-left" [size]="14" />
          {{ 'nav.adminUsers' | t }}
        </ll-link>
      </div>

      @if (loading() && !detail()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (error() && !detail()) {
        <ll-alert tone="error" [message]="error()!" [traceId]="traceId()" />
      } @else if (detail(); as u) {
        <ll-page-header [title]="u.displayName" [subtitle]="u.email">
          <ll-user-avatar headerIcon [name]="u.displayName" size="sm" />
          <div headerActions class="flex flex-wrap items-center gap-2">
            <ll-badge
              [tone]="u.status === 'Active' ? 'success' : u.status === 'Blocked' ? 'danger' : 'warning'"
              [dot]="true"
            >
              {{ statusLabelKey(u.status) | t }}
            </ll-badge>
            <ll-badge [tone]="isAdminUser() ? 'primary' : 'neutral'">
              {{ (isAdminUser() ? 'admin.roleAdmin' : 'admin.roleStudent') | t }}
            </ll-badge>
            <ll-badge tone="sky">{{ u.planCode.toUpperCase() }}</ll-badge>
            <ll-button variant="secondary" size="sm" [loading]="loading()" (clicked)="loadDetail()">
              <ll-icon name="refresh" [size]="14" />
              {{ 'common.refresh' | t }}
            </ll-button>
          </div>
        </ll-page-header>

        <ll-alert tone="info" [message]="'admin.piiAuditLoggedNotice' | t" />

        @if (error(); as err) {
          <ll-alert tone="error" [message]="err" [traceId]="traceId()" />
        }
        @if (notice(); as msg) {
          <ll-alert tone="success" [message]="msg" />
        }

        <!-- Account, Subscription & Access Controls (Admin Only) -->
        @if (sessionStore.isAdmin()) {
          <ll-card padding="lg">
            <div class="space-y-4">
              <div class="space-y-0.5">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="sliders" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.userControlsTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.userControlsHint' | t }}
                </p>
              </div>

              <div class="grid gap-4 lg:grid-cols-3">
                <!-- Plan Assignment -->
                <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)]/60 p-4 space-y-3">
                  <div class="space-y-0.5">
                    <h3 class="text-xs font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)]">
                      {{ 'admin.planColumn' | t }}
                    </h3>
                    <p class="text-xs text-[var(--color-text-muted)]">
                      {{ 'admin.userPlanControlHint' | t }}
                    </p>
                  </div>
                  <div class="flex items-center gap-2">
                    <div class="flex-1 min-w-0">
                      <ll-select
                        size="sm"
                        [options]="planOptions()"
                        [(value)]="selectedPlanCode"
                        [disabled]="savingAccount() || !planOptions().length"
                        [ariaLabel]="'admin.planColumn' | t"
                      />
                    </div>
                    <ll-button
                      size="sm"
                      variant="primary"
                      [loading]="savingPlan()"
                      [disabled]="savingAccount() || !planChanged()"
                      (clicked)="savePlan()"
                    >
                      {{ 'common.save' | t }}
                    </ll-button>
                  </div>
                </div>

                <!-- Base Role Toggle -->
                <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)]/60 p-4 space-y-3">
                  <div class="space-y-0.5">
                    <h3 class="text-xs font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)]">
                      {{ 'admin.roleColumn' | t }}
                    </h3>
                    <p class="text-xs text-[var(--color-text-muted)]">
                      {{ (isOwnAccount() ? 'admin.cannotModifySelfHint' : 'admin.userBaseRoleHint') | t }}
                    </p>
                  </div>
                  <div class="flex items-center justify-between gap-2">
                    <ll-badge [tone]="isAdminUser() ? 'primary' : 'neutral'">
                      {{ (isAdminUser() ? 'admin.roleAdmin' : 'admin.roleStudent') | t }}
                    </ll-badge>
                    <ll-button
                      size="sm"
                      variant="secondary"
                      [disabled]="savingAccount() || isOwnAccount()"
                      (clicked)="promptRoleToggle()"
                    >
                      <ll-icon name="shield" [size]="13" />
                      {{ 'admin.changeRole' | t }}
                    </ll-button>
                  </div>
                </div>

                <!-- Account Status (Block / Unblock) -->
                <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)]/60 p-4 space-y-3">
                  <div class="space-y-0.5">
                    <h3 class="text-xs font-extrabold uppercase tracking-wide text-[var(--color-text-secondary)]">
                      {{ 'common.status' | t }}
                    </h3>
                    <p class="text-xs text-[var(--color-text-muted)]">
                      {{ (isOwnAccount() ? 'admin.cannotModifySelfHint' : 'admin.userStatusControlHint') | t }}
                    </p>
                  </div>
                  <div class="flex items-center justify-between gap-2">
                    <ll-badge
                      [tone]="u.status === 'Active' ? 'success' : u.status === 'Blocked' ? 'danger' : 'warning'"
                      [dot]="true"
                    >
                      {{ statusLabelKey(u.status) | t }}
                    </ll-badge>
                    <ll-button
                      size="sm"
                      [variant]="u.status === 'Blocked' ? 'secondary' : 'danger'"
                      [disabled]="savingAccount() || isOwnAccount()"
                      (clicked)="promptStatusToggle()"
                    >
                      <ll-icon [name]="u.status === 'Blocked' ? 'unlock' : 'lock'" [size]="13" />
                      {{ (u.status === 'Blocked' ? 'admin.unblockUser' : 'admin.blockUser') | t }}
                    </ll-button>
                  </div>
                </div>
              </div>
            </div>
          </ll-card>
        }

        <div class="grid gap-6 lg:grid-cols-2">
          <!-- Profile & Language Profiles -->
          <ll-card padding="lg">
            <div class="space-y-4">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="user" [size]="17" class="text-[var(--color-primary)]" />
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

          <!-- Scoped Roles (Full Grant & Revoke Right Here) -->
          <ll-card padding="lg">
            <div class="space-y-4">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="shield" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.scopedRolesTitle' | t }}
                </h2>
                <div class="flex items-center gap-2">
                  @if (sessionStore.isAdmin()) {
                    <ll-button variant="primary" size="sm" (clicked)="openGrantRoleModal()">
                      <ll-icon name="plus" [size]="14" />
                      {{ 'admin.grantRoleBtn' | t }}
                    </ll-button>
                  }
                  <ll-link to="/admin/users" [queryParams]="{ tab: 'roles' }" variant="secondary" size="sm">
                    {{ 'admin.roleMatrixShortBtn' | t }}
                  </ll-link>
                </div>
              </div>

              <div class="space-y-2">
                @for (role of u.scopedRoles; track role.id) {
                  <div class="flex items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3.5 py-2.5 text-xs">
                    <div class="flex flex-wrap items-center gap-2">
                      <ll-badge [tone]="role.roleCode === 'Administrator' ? 'primary' : 'neutral'">
                        {{ role.roleCode }}
                      </ll-badge>
                      <span class="font-semibold text-[var(--color-text-primary)]">
                        {{ role.scopeType }}{{ role.scopeId ? ': ' + role.scopeId : '' }}
                      </span>
                    </div>
                    @if (sessionStore.isAdmin() && role.roleCode !== 'Student') {
                      <button
                        type="button"
                        [disabled]="pending.has(role.id) || isSelfAdminRole(u.id, role.roleCode)"
                        [title]="isSelfAdminRole(u.id, role.roleCode) ? ('admin.cannotRevokeSelfRole' | t) : ''"
                        (click)="roleToRevoke.set(role.id)"
                        class="text-xs font-bold text-[var(--color-danger)] hover:underline cursor-pointer disabled:opacity-40 disabled:cursor-not-allowed disabled:no-underline"
                      >
                        {{ 'security.revokeBtn' | t }}
                      </button>
                    }
                  </div>
                } @empty {
                  <p class="text-xs text-[var(--color-text-muted)] py-4 text-center">
                    {{ 'common.noResults' | t }}
                  </p>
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

            @if (u.recentAuditLogs.length === 0) {
              <p class="text-xs text-[var(--color-text-secondary)]">{{ 'common.noResults' | t }}</p>
            } @else {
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
            }
          </div>
        </ll-card>

        <!-- Grant Scoped Role Modal (Pre-bound to this User) -->
        @if (grantModalOpen()) {
          <ll-modal labelledBy="user-grant-role-modal-title" size="lg" [busy]="grantingRole()" (dismissed)="closeGrantRoleModal()">
            <form (submit)="onGrantRole($event)" class="space-y-4" novalidate>
              <div class="flex items-start justify-between gap-2">
                <div class="space-y-0.5">
                  <h2 id="user-grant-role-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="shield" [size]="18" class="text-[var(--color-primary)]" />
                    {{ 'admin.grantScopedRoleTitle' | t }}
                  </h2>
                  <p class="text-xs text-[var(--color-text-secondary)]">
                    {{ u.displayName }} · {{ u.email }}
                  </p>
                </div>
                <ll-button variant="ghost" size="sm" [disabled]="grantingRole()" (clicked)="closeGrantRoleModal()">
                  <ll-icon name="x" [size]="15" />
                </ll-button>
              </div>

              <div class="grid gap-4 sm:grid-cols-2">
                <ll-field [label]="'admin.roleColumn' | t" fieldId="user-detail-role-code">
                  <ll-select
                    inputId="user-detail-role-code"
                    [options]="roleSelectOptions()"
                    [(value)]="selectedRoleCode"
                    [disabled]="rolesOverviewResource.isLoading()"
                  />
                </ll-field>

                <ll-field [label]="'admin.scopeTypeLabel' | t" fieldId="user-detail-scope-type">
                  <ll-select
                    inputId="user-detail-scope-type"
                    [options]="scopeTypeOptions()"
                    [value]="selectedScopeType()"
                    (valueChange)="onScopeTypeChange($event)"
                    [disabled]="rolesOverviewResource.isLoading()"
                  />
                </ll-field>
              </div>

              <ll-field [label]="'admin.scopeIdLabel' | t" fieldId="user-detail-scope-id">
                @if (selectedScopeType() === 'Language') {
                  <ll-select
                    inputId="user-detail-scope-id"
                    [options]="registry.languageOptions()"
                    [(value)]="scopeLanguage"
                  />
                } @else if (selectedScopeType() === 'Course') {
                  <ll-select
                    inputId="user-detail-scope-id"
                    [options]="courseSelectOptions()"
                    [(value)]="scopeCourseId"
                    [disabled]="coursesResource.isLoading()"
                    [placeholder]="'admin.selectCoursePlaceholder' | t"
                  />
                } @else {
                  <ll-input inputId="user-detail-scope-id" [disabled]="true" value="—" />
                }
              </ll-field>

              <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
                <ll-button variant="secondary" [disabled]="grantingRole()" (clicked)="closeGrantRoleModal()">
                  {{ 'common.cancel' | t }}
                </ll-button>
                <ll-button type="submit" variant="primary" [loading]="grantingRole()" [disabled]="!canGrantRole()">
                  {{ 'admin.grantRoleBtn' | t }}
                </ll-button>
              </div>
            </form>
          </ll-modal>
        }
      }

      <!-- Account Action Confirm Dialog (Block / Unblock / Base Role) -->
      <ll-confirm-dialog
        [open]="pendingAccountAction() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="accountConfirmMessage()"
        [confirmLabel]="'common.confirm' | t"
        [cancelLabel]="'common.cancel' | t"
        [destructive]="pendingAccountAction()?.kind === 'block'"
        [loading]="savingAccount()"
        (confirmed)="executePendingAccountAction()"
        (cancelled)="pendingAccountAction.set(null)"
      />

      <!-- Revoke Sessions Confirm Dialog -->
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

      <!-- Revoke Scoped Role Confirm Dialog -->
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
  private readonly billingApi = inject(BillingApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);
  protected readonly registry = inject(LanguageRegistryStore);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly loading = signal(true);
  protected readonly pending = new PendingRows();
  protected readonly revoking = signal(false);
  protected readonly savingPlan = signal(false);
  protected readonly savingAccount = signal(false);
  protected readonly grantingRole = signal(false);
  protected readonly confirmRevokeSessionsOpen = signal(false);
  protected readonly roleToRevoke = signal<string | null>(null);
  protected readonly pendingAccountAction = signal<PendingAccountAction | null>(null);
  protected readonly grantModalOpen = signal(false);
  protected readonly detail = signal<AdminUserDetailDto | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly selectedPlanCode = linkedSignal(() => this.detail()?.planCode ?? 'free');
  protected readonly selectedRoleCode = signal('');
  protected readonly scopeLanguage = this.registry.languageSelection();
  protected readonly scopeCourseId = signal('');

  private readonly plansResource = rxResource({
    params: () => (this.sessionStore.isAdmin() ? true : undefined),
    stream: () => this.billingApi.getPlans(),
  });
  protected readonly planOptions = computed<readonly UiSelectOption[]>(() =>
    this.plansResource.hasValue()
      ? this.plansResource.value().map((plan) => ({ value: plan.code, label: plan.name }))
      : [],
  );

  protected readonly rolesOverviewResource = rxResource({
    params: () => (this.grantModalOpen() ? true : undefined),
    stream: () => this.api.getRolesOverview(),
  });
  private readonly rolesOverview = computed(() =>
    this.rolesOverviewResource.hasValue() ? this.rolesOverviewResource.value() : null,
  );
  protected readonly selectedScopeType = linkedSignal<GrantScopedRoleRequest['scopeType']>(() => {
    const types = this.rolesOverview()?.scopeTypes;
    return types?.find((scope) => scope === 'Language') ?? types?.[0] ?? 'Language';
  });
  protected readonly roleSelectOptions = computed<readonly UiSelectOption[]>(() =>
    (this.rolesOverview()?.roles ?? [])
      .filter((r) => r.isStaff)
      .map((r) => ({ value: r.code, label: r.name })),
  );
  protected readonly scopeTypeOptions = computed<readonly UiSelectOption[]>(() =>
    (this.rolesOverview()?.scopeTypes ?? []).map((value) => ({ value, label: value })),
  );

  protected readonly coursesResource = rxResource({
    params: () => (this.grantModalOpen() && this.selectedScopeType() === 'Course' ? true : undefined),
    stream: () =>
      this.coursesApi.queryCourses({
        search: null,
        targetLanguage: null,
        levelCode: null,
        status: null,
        page: 1,
        pageSize: 100,
      }),
  });
  protected readonly courseSelectOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value().items : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: `${c.targetLanguage.toUpperCase()} ${c.levelCode}`,
    })),
  );

  protected readonly isOwnAccount = computed(
    () => !!this.detail() && this.sessionStore.user()?.id === this.detail()!.id,
  );
  protected readonly isAdminUser = computed(() =>
    (this.detail()?.scopedRoles ?? []).some((r) => r.roleCode === IDENTITY_ROLES.administrator),
  );
  protected readonly planChanged = computed(() => {
    const current = this.detail()?.planCode;
    return !!current && this.selectedPlanCode() !== current;
  });
  protected readonly resolvedScopeId = computed(() => {
    switch (this.selectedScopeType()) {
      case 'Global':
        return null;
      case 'Language':
        return this.scopeLanguage();
      case 'Course':
        return this.scopeCourseId().trim();
    }
  });
  protected readonly canGrantRole = computed(
    () =>
      !this.grantingRole() &&
      this.roleSelectOptions().some((r) => r.value === this.selectedRoleCode()) &&
      (this.selectedScopeType() === 'Global' ||
        (this.selectedScopeType() === 'Course' && !!this.resolvedScopeId()) ||
        (this.selectedScopeType() === 'Language' &&
          this.registry.languageOptions().some((l) => l.value === this.resolvedScopeId()))),
  );
  protected readonly accountConfirmMessage = computed(() => {
    const action = this.pendingAccountAction();
    const u = this.detail();
    if (!action || !u) return '';
    if (action.kind === 'role') {
      return this.i18n.translate('admin.confirmRoleMessage', {
        name: u.displayName,
        email: u.email,
        role: action.targetRole ?? '',
      });
    }
    return this.i18n.translate('admin.confirmBlockMessage', {
      name: u.displayName,
      email: u.email,
    });
  });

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

  protected async savePlan(): Promise<void> {
    const u = this.detail();
    const nextPlan = this.selectedPlanCode();
    if (!u || !this.planChanged() || this.savingAccount()) return;

    this.savingPlan.set(true);
    this.savingAccount.set(true);
    this.error.set(null);
    this.traceId.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(
        this.api.updateUser(u.id, {
          planCode: nextPlan,
          expectedCredentialsVersion: u.credentialsVersion,
        }),
      );
      this.notice.set(this.i18n.translate('admin.userUpdatedNotice', { name: u.displayName }));
      await this.loadDetail();
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.savingPlan.set(false);
      this.savingAccount.set(false);
    }
  }

  protected promptRoleToggle(): void {
    const nextRole = this.isAdminUser() ? IDENTITY_ROLES.student : IDENTITY_ROLES.administrator;
    this.pendingAccountAction.set({ kind: 'role', targetRole: nextRole });
  }

  protected promptStatusToggle(): void {
    const u = this.detail();
    if (!u) return;
    this.pendingAccountAction.set({
      kind: u.status === 'Blocked' ? 'unblock' : 'block',
    });
  }

  protected async executePendingAccountAction(): Promise<void> {
    const action = this.pendingAccountAction();
    const u = this.detail();
    if (!action || !u || this.savingAccount()) return;

    this.savingAccount.set(true);
    this.error.set(null);
    this.traceId.set(null);
    this.notice.set(null);
    try {
      const payload =
        action.kind === 'role'
          ? { role: action.targetRole, expectedCredentialsVersion: u.credentialsVersion }
          : {
              status: (action.kind === 'block' ? 'Blocked' : 'Active') as UserStatusValue,
              expectedCredentialsVersion: u.credentialsVersion,
            };
      await firstValueFrom(this.api.updateUser(u.id, payload));
      this.pendingAccountAction.set(null);
      this.notice.set(this.i18n.translate('admin.userUpdatedNotice', { name: u.displayName }));
      await this.loadDetail();
    } catch (err: unknown) {
      this.pendingAccountAction.set(null);
      this.handleError(err);
    } finally {
      this.savingAccount.set(false);
    }
  }

  protected openGrantRoleModal(): void {
    this.error.set(null);
    this.selectedRoleCode.set('');
    this.scopeCourseId.set('');
    this.grantModalOpen.set(true);
  }

  protected closeGrantRoleModal(): void {
    if (this.grantingRole()) return;
    this.grantModalOpen.set(false);
  }

  protected onScopeTypeChange(value: string): void {
    const scope = this.rolesOverview()?.scopeTypes.find((item) => item === value);
    if (scope && this.selectedScopeType() !== scope) {
      this.scopeCourseId.set('');
      this.selectedScopeType.set(scope);
    }
  }

  protected async onGrantRole(event: Event): Promise<void> {
    event.preventDefault();
    const u = this.detail();
    if (!u || !this.canGrantRole()) return;

    this.grantingRole.set(true);
    this.error.set(null);
    this.traceId.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(
        this.api.grantScopedRole(u.id, {
          roleCode: this.selectedRoleCode(),
          scopeType: this.selectedScopeType(),
          scopeId: this.resolvedScopeId(),
        }),
      );
      this.grantModalOpen.set(false);
      this.notice.set(this.i18n.translate('admin.scopedRoleGrantedNotice'));
      await this.loadDetail();
    } catch (err: unknown) {
      this.handleError(err);
    } finally {
      this.grantingRole.set(false);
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
      this.notice.set(this.i18n.translate('admin.userSessionsRevokedNotice'));
      await this.loadDetail();
    } catch (err: unknown) {
      this.confirmRevokeSessionsOpen.set(false);
      this.handleError(err);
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
    return this.sessionStore.user()?.id === userId && roleCode === IDENTITY_ROLES.administrator;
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
      this.notice.set(this.i18n.translate('admin.scopedRoleRevokedNotice'));
      await this.loadDetail();
    } catch (err: unknown) {
      this.roleToRevoke.set(null);
      this.handleError(err);
    } finally {
      this.pending.finish(assignmentId);
    }
  }

  private handleError(err: unknown): void {
    if (isApiError(err)) {
      this.error.set(err.detail);
      this.traceId.set(err.traceId);
    } else {
      this.error.set(this.i18n.translate('common.errorGeneric'));
    }
  }
}
