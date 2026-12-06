import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiPageHeader,
  UiStateBox,
} from '../../../shared/ui';
import {
  AdminRolesOverviewDto,
  AdminUsersApiService,
  AdminUserSummaryDto,
} from '../users/admin-users-api.service';

@Component({
  selector: 'll-admin-roles-page',
  imports: [
    DatePipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiPageHeader,
    UiStateBox,
  ],
  template: `
    <section class="space-y-6 pb-8">
      <ll-page-header [title]="'nav.adminRoles' | t" [subtitle]="'admin.rolesSubtitle' | t">
        <svg headerIcon width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z" />
        </svg>
      </ll-page-header>

      @if (error(); as err) {
        <ll-alert tone="error" [message]="err" [traceId]="traceId()" />
      }
      @if (notice(); as msg) {
        <ll-alert tone="success" [message]="msg | t" />
      }

      <!-- Role Permissions Matrix (#118) -->
      <ll-card padding="lg">
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
            {{ 'admin.roleMatrixTitle' | t }}
          </h2>
          <div class="overflow-x-auto">
            <table class="w-full text-left text-xs sm:text-sm">
              <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                <tr>
                  <th scope="col" class="py-2.5 pr-4">Role</th>
                  <th scope="col" class="py-2.5 pr-4">CMS Edit</th>
                  <th scope="col" class="py-2.5 pr-4">CMS Review</th>
                  <th scope="col" class="py-2.5 pr-4">Publish</th>
                  <th scope="col" class="py-2.5 pr-4">Support &amp; Audit</th>
                  <th scope="col" class="py-2.5">Global Admin</th>
                </tr>
              </thead>
              <tbody class="divide-y divide-[var(--color-border)]">
                @for (row of matrix; track row.code) {
                  <tr>
                    <td class="py-2.5 pr-4 font-extrabold text-[var(--color-text-primary)]">
                      <ll-badge [tone]="row.code === 'Administrator' ? 'primary' : 'neutral'">{{ row.code }}</ll-badge>
                    </td>
                    <td class="py-2.5 pr-4">{{ row.edit ? '✓' : '—' }}</td>
                    <td class="py-2.5 pr-4">{{ row.review ? '✓' : '—' }}</td>
                    <td class="py-2.5 pr-4">{{ row.publish ? '✓' : '—' }}</td>
                    <td class="py-2.5 pr-4">{{ row.support ? '✓' : '—' }}</td>
                    <td class="py-2.5">{{ row.admin ? '✓' : '—' }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      </ll-card>

      <!-- Grant Scoped Role Form -->
      <ll-card padding="lg">
        <form (submit)="onGrant($event)" class="space-y-4" novalidate>
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
            + {{ 'admin.grantScopedRoleTitle' | t }}
          </h2>
          <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <label class="space-y-1 text-xs font-bold text-[var(--color-text-secondary)]">
              <span>{{ 'nav.adminUsers' | t }}</span>
              <select
                [value]="selectedUserId()"
                (change)="selectedUserId.set($any($event.target).value)"
                class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-sm text-[var(--color-text-primary)]"
              >
                @for (u of users(); track u.id) {
                  <option [value]="u.id">{{ u.displayName }} ({{ u.email }})</option>
                }
              </select>
            </label>

            <label class="space-y-1 text-xs font-bold text-[var(--color-text-secondary)]">
              <span>{{ 'admin.roleColumn' | t }}</span>
              <select
                [value]="selectedRoleCode()"
                (change)="selectedRoleCode.set($any($event.target).value)"
                class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-sm text-[var(--color-text-primary)]"
              >
                <option value="Editor">Editor</option>
                <option value="Reviewer">Reviewer</option>
                <option value="Publisher">Publisher</option>
                <option value="Support">Support</option>
                <option value="Administrator">Administrator</option>
              </select>
            </label>

            <label class="space-y-1 text-xs font-bold text-[var(--color-text-secondary)]">
              <span>{{ 'admin.scopeTypeLabel' | t }}</span>
              <select
                [value]="selectedScopeType()"
                (change)="selectedScopeType.set($any($event.target).value)"
                class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-sm text-[var(--color-text-primary)]"
              >
                <option value="Global">Global</option>
                <option value="Language">Language</option>
                <option value="Course">Course</option>
              </select>
            </label>

            <label class="space-y-1 text-xs font-bold text-[var(--color-text-secondary)]">
              <span>{{ 'admin.scopeIdLabel' | t }}</span>
              <input
                type="text"
                [disabled]="selectedScopeType() === 'Global'"
                [value]="scopeIdInput()"
                (input)="scopeIdInput.set($any($event.target).value)"
                placeholder="es / course-id"
                class="w-full rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-2 text-sm text-[var(--color-text-primary)] disabled:opacity-50"
              />
            </label>
          </div>

          <div class="flex justify-end">
            <ll-button type="submit" [loading]="saving()" [disabled]="!selectedUserId()">
              {{ 'admin.grantRoleBtn' | t }}
            </ll-button>
          </div>
        </form>
      </ll-card>

      <!-- Active Staff Scoped Assignments -->
      <ll-card padding="lg">
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
              {{ 'admin.activeRoleAssignmentsTitle' | t }} ({{ filteredAssignments().length }})
            </h2>
            <select
              [value]="filterRole()"
              (change)="filterRole.set($any($event.target).value)"
              [attr.aria-label]="'admin.roleColumn' | t"
              class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3 py-1.5 text-xs font-semibold"
            >
              <option value="">{{ 'common.all' | t }}</option>
              <option value="Administrator">Administrator</option>
              <option value="Editor">Editor</option>
              <option value="Reviewer">Reviewer</option>
              <option value="Publisher">Publisher</option>
              <option value="Support">Support</option>
            </select>
          </div>

          @if (loading()) {
            <ll-state-box kind="loading" [title]="'common.loading' | t" />
          } @else if (filteredAssignments().length === 0) {
            <ll-state-box kind="empty" [title]="'common.noResults' | t" />
          } @else {
            <div class="overflow-x-auto">
              <table class="w-full text-left text-xs sm:text-sm">
                <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                  <tr>
                    <th scope="col" class="py-2.5 pr-4">User</th>
                    <th scope="col" class="py-2.5 pr-4">Role</th>
                    <th scope="col" class="py-2.5 pr-4">Scope</th>
                    <th scope="col" class="py-2.5 pr-4">Granted</th>
                    <th scope="col" class="py-2.5 text-right">{{ 'common.actions' | t }}</th>
                  </tr>
                </thead>
                <tbody class="divide-y divide-[var(--color-border)]">
                  @for (a of filteredAssignments(); track a.assignmentId) {
                    <tr>
                      <td class="py-2.5 pr-4">
                        <a [routerLink]="['/admin/users', a.userId]" class="font-bold text-[var(--color-primary)] hover:underline">
                          {{ a.displayName }}
                        </a>
                        <div class="text-xs text-[var(--color-text-secondary)]">{{ a.userEmail }}</div>
                      </td>
                      <td class="py-2.5 pr-4">
                        <ll-badge [tone]="a.roleCode === 'Administrator' ? 'primary' : 'neutral'">{{ a.roleCode }}</ll-badge>
                      </td>
                      <td class="py-2.5 pr-4 font-mono text-xs">
                        {{ a.scopeType }}{{ a.scopeId ? ':' + a.scopeId : '' }}
                      </td>
                      <td class="py-2.5 pr-4 text-xs">{{ a.grantedAtUtc | date : 'short' }}</td>
                      <td class="py-2.5 text-right">
                        <ll-button
                          variant="danger"
                          size="sm"
                          (clicked)="onRevoke(a.userId, a.assignmentId)"
                        >
                          {{ 'security.revokeBtn' | t }}
                        </ll-button>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        </div>
      </ll-card>
    </section>
  `,
})
export class AdminRolesPage implements OnInit {
  private readonly api = inject(AdminUsersApiService);

  protected readonly matrix = [
    { code: 'Administrator', edit: true, review: true, publish: true, support: true, admin: true },
    { code: 'Publisher', edit: true, review: true, publish: true, support: false, admin: false },
    { code: 'Reviewer', edit: false, review: true, publish: false, support: false, admin: false },
    { code: 'Editor', edit: true, review: false, publish: false, support: false, admin: false },
    { code: 'Support', edit: false, review: false, publish: false, support: true, admin: false },
    { code: 'Student', edit: false, review: false, publish: false, support: false, admin: false },
  ] as const;

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly overview = signal<AdminRolesOverviewDto | null>(null);
  protected readonly users = signal<readonly AdminUserSummaryDto[]>([]);
  protected readonly filterRole = signal('');
  protected readonly selectedUserId = signal('');
  protected readonly selectedRoleCode = signal('Editor');
  protected readonly selectedScopeType = signal<'Global' | 'Language' | 'Course'>('Language');
  protected readonly scopeIdInput = signal('es');
  protected readonly error = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly filteredAssignments = computed(() => {
    const all = this.overview()?.assignments ?? [];
    const role = this.filterRole();
    return role ? all.filter((a) => a.roleCode === role) : all;
  });

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  protected async reload(): Promise<void> {
    this.loading.set(true);
    try {
      const [rolesOv, usersPage] = await Promise.all([
        firstValueFrom(this.api.getRolesOverview()),
        firstValueFrom(this.api.queryUsers({ search: null, status: null, page: 1, pageSize: 50 })),
      ]);
      this.overview.set(rolesOv);
      this.users.set(usersPage.items);
      if (!this.selectedUserId() && usersPage.items.length > 0) {
        this.selectedUserId.set(usersPage.items[0].id);
      }
    } catch (err: unknown) {
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected async onGrant(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.selectedUserId() || this.saving()) return;
    this.saving.set(true);
    this.error.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(
        this.api.grantScopedRole(this.selectedUserId(), {
          roleCode: this.selectedRoleCode(),
          scopeType: this.selectedScopeType(),
          scopeId: this.selectedScopeType() === 'Global' ? null : this.scopeIdInput().trim(),
        }),
      );
      this.notice.set('admin.scopedRoleGrantedNotice');
      await this.reload();
    } catch (err: unknown) {
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      }
    } finally {
      this.saving.set(false);
    }
  }

  protected async onRevoke(userId: string, assignmentId: string): Promise<void> {
    this.error.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(this.api.revokeScopedRole(userId, assignmentId));
      this.notice.set('admin.scopedRoleRevokedNotice');
      await this.reload();
    } catch (err: unknown) {
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      }
    }
  }
}
