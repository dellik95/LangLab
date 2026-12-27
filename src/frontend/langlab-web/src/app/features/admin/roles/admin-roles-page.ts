import { PendingRows } from '../pending-rows';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom, forkJoin } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { SessionStore } from '../../../core/session/session.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStateBox,
} from '../../../shared/ui';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import {
  AdminRoleAssignmentOverviewDto,
  AdminUsersApiService,
  GrantScopedRoleRequest,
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
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiPageHeader,
    UiSelect,
    UiStateBox,
  ],
  template: `
    <section class="space-y-6 pb-8">
      @if (!embedded()) {
        <ll-page-header [title]="'nav.adminRoles' | t" [subtitle]="'admin.rolesSubtitle' | t">
          <ll-icon headerIcon name="shield" [size]="22" />
          <ll-button headerActions variant="primary" (clicked)="openGrantModal()">
            <ll-icon name="plus" [size]="16" />
            {{ 'admin.grantScopedRoleTitle' | t }}
          </ll-button>
        </ll-page-header>
      } @else {
        <div class="flex flex-wrap items-center justify-between gap-3">
          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'admin.rolesSubtitle' | t }}
          </p>
          <ll-button variant="primary" size="sm" (clicked)="openGrantModal()">
            <ll-icon name="plus" [size]="15" />
            {{ 'admin.grantScopedRoleTitle' | t }}
          </ll-button>
        </div>
      }

      @if (rolesResource.error()) {
        <ll-state-box kind="error" [title]="'common.errorGeneric' | t"
                      [actionLabel]="'common.retry' | t" (action)="rolesResource.reload()" />
      }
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
              <caption class="sr-only">{{ 'admin.roleMatrixTitle' | t }}</caption>
              <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                <tr>
                  <th scope="col" class="py-2.5 pr-4">{{ 'controls.role' | t }}</th>
                  <th scope="col" class="py-2.5 pr-4">{{ 'controls.cmsEdit' | t }}</th>
                  <th scope="col" class="py-2.5 pr-4">{{ 'controls.cmsReview' | t }}</th>
                  <th scope="col" class="py-2.5 pr-4">{{ 'controls.publish' | t }}</th>
                  <th scope="col" class="py-2.5 pr-4">{{ 'controls.audit' | t }}</th>
                  <th scope="col" class="py-2.5">{{ 'controls.global' | t }}</th>
                </tr>
              </thead>
              <tbody class="divide-y divide-[var(--color-border)]">
                @for (row of matrix(); track row.code) {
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

      <!-- Active Staff Scoped Assignments -->
      <ll-card padding="lg">
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)]">
              {{ 'admin.activeRoleAssignmentsTitle' | t }} ({{ filteredAssignments().length }})
            </h2>
            <div class="w-48">
              <ll-select
                size="sm"
                icon="filter"
                [options]="roleFilterOptions()"
                [(value)]="filterRole"
                [ariaLabel]="'admin.roleColumn' | t"
              />
            </div>
          </div>

          @if (loading()) {
            <ll-state-box kind="loading" [title]="'common.loading' | t" />
          } @else if (filteredAssignments().length === 0) {
            <ll-state-box kind="empty" [title]="'common.noResults' | t" />
          } @else {
            <div class="overflow-x-auto">
              <table class="w-full text-left text-xs sm:text-sm">
                <caption class="sr-only">{{ 'admin.activeRoleAssignmentsTitle' | t }}</caption>
                <thead class="border-b border-[var(--color-border)] text-xs uppercase text-[var(--color-text-secondary)]">
                  <tr>
                    <th scope="col" class="py-2.5 pr-4">{{ 'controls.user' | t }}</th>
                    <th scope="col" class="py-2.5 pr-4">{{ 'controls.role' | t }}</th>
                    <th scope="col" class="py-2.5 pr-4">{{ 'controls.scope' | t }}</th>
                    <th scope="col" class="py-2.5 pr-4">{{ 'controls.granted' | t }}</th>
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
                      <td class="py-2.5 pr-4 text-xs">
                        @if (isValidDate(a.grantedAtUtc)) {
                          {{ a.grantedAtUtc | date : 'short' : undefined : formatLocale() }}
                        } @else {
                          —
                        }
                      </td>
                      <td class="py-2.5 text-right">
                        <ll-button
                          variant="danger"
                          size="sm"
                          [disabled]="isOwnAdminAssignment(a)"
                          [title]="isOwnAdminAssignment(a) ? ('admin.cannotRevokeSelfRole' | t) : ''"
                          [loading]="pending.has(a.assignmentId)" (clicked)="assignmentToRevoke.set(a)"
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

      <!-- Grant Scoped Role Modal -->
      @if (grantModalOpen()) {
        <ll-modal labelledBy="grant-role-modal-title" size="xl" [busy]="saving()" (dismissed)="closeGrantModal()">
          <form (submit)="onGrant($event)" class="space-y-4" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="grant-role-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="shield" [size]="18" class="text-[var(--color-primary)]" />
                {{ 'admin.grantScopedRoleTitle' | t }}
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="saving()" (clicked)="closeGrantModal()">
                <ll-icon name="x" [size]="15" />
                {{ 'common.close' | t }}
              </ll-button>
            </div>

            <div class="grid gap-4 sm:grid-cols-2">
              <ll-field [label]="'nav.adminUsers' | t" fieldId="role-user">
                <ll-select inputId="role-user" [options]="userSelectOptions()" [(value)]="selectedUserId" />
              </ll-field>

              <ll-field [label]="'admin.roleColumn' | t" fieldId="role-code">
                <ll-select inputId="role-code" [options]="roleSelectOptions()" [(value)]="selectedRoleCode" />
              </ll-field>

              <ll-field [label]="'admin.scopeTypeLabel' | t" fieldId="role-scope">
                <ll-select inputId="role-scope" [options]="scopeTypeOptions()" [value]="selectedScopeType()" (valueChange)="onScopeTypeChange($event)" />
              </ll-field>

              <ll-field [label]="'admin.scopeIdLabel' | t" fieldId="role-scope-id">
                @if (selectedScopeType() === 'Language') {
                  <ll-select inputId="role-scope-id" [options]="registry.languageOptions()" [(value)]="scopeLanguage" />
                } @else if (selectedScopeType() === 'Course') {
                  <ll-select
                    inputId="role-scope-id"
                    [options]="courseSelectOptions()"
                    [(value)]="scopeIdInput"
                    [disabled]="coursesResource.isLoading()"
                    [placeholder]="'admin.selectCoursePlaceholder' | t"
                  />
                } @else {
                  <ll-input inputId="role-scope-id" [disabled]="true" value="—" />
                }
              </ll-field>
            </div>

            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="saving()" (clicked)="closeGrantModal()">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" [loading]="saving()" [disabled]="!canGrant()">
                {{ 'admin.grantRoleBtn' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <ll-confirm-dialog
        [open]="assignmentToRevoke() !== null"
        [title]="'admin.confirmActionTitle' | t"
        [message]="'editor.revokeRole' | t"
        [confirmLabel]="'security.revokeBtn' | t"
        [cancelLabel]="'common.cancel' | t"
        [destructive]="true"
        [loading]="assignmentToRevoke() !== null && pending.has(assignmentToRevoke()!.assignmentId)"
        (confirmed)="confirmRevoke()"
        (cancelled)="assignmentToRevoke.set(null)"
      />
    </section>
  `,
})
export class AdminRolesPage {
  readonly embedded = input(false);

  private readonly i18n = inject(I18nStore);
  private readonly session = inject(SessionStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly api = inject(AdminUsersApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);

  protected isValidDate(iso: string | null | undefined): boolean {
    if (!iso) return false;
    const year = new Date(iso).getUTCFullYear();
    return Number.isFinite(year) && year > 1970;
  }

  protected isOwnAdminAssignment(a: AdminRoleAssignmentOverviewDto): boolean {
    return a.userId === this.session.user()?.id && a.roleCode === 'Administrator';
  }
  protected readonly rolesResource = rxResource({
    stream: () => forkJoin({
      overview: this.api.getRolesOverview(),
      users: this.api.queryUsers({ search: null, status: null, page: 1, pageSize: 50 }),
    }),
  });
  protected readonly loading = this.rolesResource.isLoading;
  protected readonly pending = new PendingRows();
  protected readonly saving = signal(false);
  protected readonly overview = computed(() => this.rolesResource.hasValue() ? this.rolesResource.value().overview : null);
  protected readonly users = computed(() => this.rolesResource.hasValue() ? this.rolesResource.value().users.items : []);
  protected readonly matrix = computed(() => this.overview()?.roles ?? []);
  protected readonly filterRole = signal('');
  protected readonly selectedUserId = signal('');
  protected readonly selectedRoleCode = signal('');
  protected readonly selectedScopeType = linkedSignal<GrantScopedRoleRequest['scopeType']>(() => {
    const types = this.overview()?.scopeTypes;
    return types?.find(scope => scope === 'Language') ?? types?.[0] ?? 'Language';
  });
  protected readonly registry = inject(LanguageRegistryStore);
  protected readonly scopeLanguage = this.registry.languageSelection();
  protected readonly scopeIdInput = signal('');
  protected readonly scopeId = computed(() => {
    switch (this.selectedScopeType()) {
      case 'Global': return null;
      case 'Language': return this.scopeLanguage();
      case 'Course': return this.scopeIdInput().trim();
    }
  });
  protected readonly grantModalOpen = signal(false);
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
  protected readonly assignmentToRevoke = signal<AdminRoleAssignmentOverviewDto | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  protected readonly filteredAssignments = computed(() => {
    const all = this.overview()?.assignments ?? [];
    const role = this.filterRole();
    return role ? all.filter((a) => a.roleCode === role) : all;
  });

  protected readonly userSelectOptions = computed<readonly UiSelectOption[]>(() =>
    this.users().map((u) => ({ value: u.id, label: u.displayName, description: u.email })),
  );

  protected readonly roleSelectOptions = computed(() =>
    this.matrix().filter(role => role.isStaff).map(role => ({ value: role.code, label: role.name })));
  protected readonly roleFilterOptions = computed(() => [
    { value: '', label: this.i18n.translate('editor.allRoles') },
    ...this.roleSelectOptions(),
  ]);
  protected readonly scopeTypeOptions = computed(() =>
    (this.overview()?.scopeTypes ?? []).map(value => ({ value, label: value })));
  protected readonly canGrant = computed(() => !this.saving() && !this.loading() &&
    this.users().some(user => user.id === this.selectedUserId()) &&
    this.roleSelectOptions().some(role => role.value === this.selectedRoleCode()) &&
    !!this.overview()?.scopeTypes.includes(this.selectedScopeType()) &&
    (this.selectedScopeType() === 'Global' ||
     (this.selectedScopeType() === 'Course' && !!this.scopeId()) ||
     (this.selectedScopeType() === 'Language' && this.registry.languageOptions().some(l => l.value === this.scopeId()))));

  protected openGrantModal(): void {
    this.error.set(null);
    this.grantModalOpen.set(true);
  }

  protected closeGrantModal(): void {
    if (this.saving()) return;
    this.grantModalOpen.set(false);
  }

  protected onScopeTypeChange(value: string): void {
    const scope = this.overview()?.scopeTypes.find(item => item === value);
    if (scope && this.selectedScopeType() !== scope) {
      this.scopeIdInput.set('');
      this.selectedScopeType.set(scope);
    }
  }

  protected async onGrant(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.canGrant()) return;
    this.saving.set(true);
    this.traceId.set(null);
    this.error.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(
        this.api.grantScopedRole(this.selectedUserId(), {
          roleCode: this.selectedRoleCode(),
          scopeType: this.selectedScopeType(),
          scopeId: this.scopeId(),
        }),
      );
      this.grantModalOpen.set(false);
      this.notice.set('admin.scopedRoleGrantedNotice');
      this.rolesResource.reload();
    } catch (err: unknown) {
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      } else this.error.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.saving.set(false);
    }
  }

  protected async confirmRevoke(): Promise<void> {
    const target = this.assignmentToRevoke();
    if (!target || this.pending.has(target.assignmentId)) return;
    this.pending.start(target.assignmentId);
    this.traceId.set(null);
    this.error.set(null);
    this.notice.set(null);
    try {
      await firstValueFrom(this.api.revokeScopedRole(target.userId, target.assignmentId));
      this.assignmentToRevoke.set(null);
      this.notice.set('admin.scopedRoleRevokedNotice');
      this.rolesResource.reload();
    } catch (err: unknown) {
      this.assignmentToRevoke.set(null);
      if (isApiError(err)) {
        this.error.set(err.detail);
        this.traceId.set(err.traceId);
      } else this.error.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.pending.finish(target.assignmentId);
    }
  }
}
