import { rxResource } from '@angular/core/rxjs-interop';
import { BillingApiService } from '../../../core/billing/billing-api.service';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { IDENTITY_ROLES, SessionStore } from '../../../core/session/session.store';
import {
  BadgeTone,
  PillOption,
  UiAlert,
  UiBadge,
  UiButton,
  UiConfirmDialog,
  UiDataTable,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiPillFilter,
  UiSelect,
  UiSelectOption,
  UiStatCard,
} from '../../../shared/ui';
import { UserAvatar } from '../../../shared/ui/shell';
import {
  AdminUsersApiService,
  AdminUserSummaryDto,
  UserStatusValue,
} from './admin-users-api.service';

const DEFAULT_PAGE_SIZE = 20;

interface PendingUserAction {
  readonly kind: 'block' | 'unblock' | 'role';
  readonly user: AdminUserSummaryDto;
  readonly targetRole?: string;
}

@Component({
  selector: 'll-admin-users-page',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiConfirmDialog,
    UiDataTable,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiPillFilter,
    UiSelect,
    UiStatCard,
    UserAvatar,
  ],
  templateUrl: './admin-users-page.html',
})
export class AdminUsersPage {
  private readonly api = inject(AdminUsersApiService);
  private readonly i18n = inject(I18nStore);
  private readonly sessionStore = inject(SessionStore);

  protected readonly searchText = signal('');
  protected readonly statusFilter = signal('');
  protected readonly page = signal(1);
  protected readonly saving = signal(false);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly pendingAction = signal<PendingUserAction | null>(null);

  protected readonly statusOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('common.all') },
    { value: 'Active', label: this.i18n.translate('admin.userActive') },
    { value: 'Pending', label: this.i18n.translate('admin.userPending') },
    { value: 'Blocked', label: this.i18n.translate('admin.userBlocked') },
  ]);

  protected readonly usersResource = resource({
    params: () => ({
      search: this.searchText().trim() || null,
      status: (this.statusFilter() || null) as UserStatusValue | null,
      page: this.page(),
      pageSize: DEFAULT_PAGE_SIZE,
    }),
    loader: ({ params }) => firstValueFrom(this.api.queryUsers(params)),
  });

  protected readonly items = computed(() => this.usersResource.value()?.items ?? []);
  protected readonly totalPages = computed(() => this.usersResource.value()?.totalPages ?? 1);
  protected readonly totalUsersCount = computed(() => this.usersResource.value()?.totalCount ?? 0);
  protected readonly activeCount = computed(() => this.items().filter((u) => u.status === 'Active').length);
  protected readonly pendingCount = computed(() => this.items().filter((u) => u.status === 'Pending').length);
  protected readonly adminCount = computed(() => this.items().filter((u) => u.role === IDENTITY_ROLES.administrator).length);

  protected readonly confirmMessage = computed(() => {
    const action = this.pendingAction();
    if (!action) {
      return '';
    }
    if (action.kind === 'role') {
      return this.i18n.translate('admin.confirmRoleMessage', {
        name: action.user.displayName,
        email: action.user.email,
        role: action.targetRole ?? '',
      });
    }
    return this.i18n.translate('admin.confirmBlockMessage', {
      name: action.user.displayName,
      email: action.user.email,
    });
  });

  private readonly billing = inject(BillingApiService);
  private readonly plans = rxResource({ stream: () => this.billing.getPlans() });
  protected readonly planOptions = computed<readonly UiSelectOption[]>(() =>
    this.plans.hasValue() ? this.plans.value().map(plan => ({ value: plan.code, label: plan.name })) : [],
  );

  protected onSearchChange(next: string): void {
    this.searchText.set(next);
    this.page.set(1);
  }

  protected onStatusChange(next: string): void {
    this.statusFilter.set(next);
    this.page.set(1);
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
  }

  protected statusTone(status: UserStatusValue): BadgeTone {
    switch (status) {
      case 'Active':
        return 'success';
      case 'Blocked':
        return 'danger';
      default:
        return 'warning';
    }
  }

  protected statusLabelKey(status: UserStatusValue): string {
    switch (status) {
      case 'Active':
        return 'admin.userActive';
      case 'Blocked':
        return 'admin.userBlocked';
      default:
        return 'admin.userPending';
    }
  }

  protected isCurrentUser(user: AdminUserSummaryDto): boolean {
    return this.sessionStore.user()?.id === user.id;
  }

  protected promptRoleToggle(user: AdminUserSummaryDto): void {
    const nextRole =
      user.role === IDENTITY_ROLES.administrator
        ? IDENTITY_ROLES.student
        : IDENTITY_ROLES.administrator;
    this.pendingAction.set({ kind: 'role', user, targetRole: nextRole });
  }

  protected promptStatusToggle(user: AdminUserSummaryDto): void {
    this.pendingAction.set({
      kind: user.status === 'Blocked' ? 'unblock' : 'block',
      user,
    });
  }

  protected async onPlanValueChange(user: AdminUserSummaryDto, next: string): Promise<void> {
    const nextPlan = this.planOptions().find(option => option.value === next)?.value;
    if (!nextPlan || this.saving() || nextPlan === (user.planCode ?? 'free')) {
      return;
    }

    this.saving.set(true);
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      await firstValueFrom(
        this.api.updateUser(user.id, {
          planCode: nextPlan,
          expectedCredentialsVersion: user.credentialsVersion,
        }),
      );
      this.successMessage.set(
        this.i18n.translate('admin.userUpdatedNotice', { name: user.displayName }),
      );
      this.usersResource.reload();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }

  protected async executePendingAction(): Promise<void> {
    const action = this.pendingAction();
    if (!action || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.successMessage.set(null);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const payload =
        action.kind === 'role'
          ? { role: action.targetRole, expectedCredentialsVersion: action.user.credentialsVersion }
          : {
              status: (action.kind === 'block' ? 'Blocked' : 'Active') as UserStatusValue,
              expectedCredentialsVersion: action.user.credentialsVersion,
            };

      await firstValueFrom(this.api.updateUser(action.user.id, payload));
      this.pendingAction.set(null);
      this.successMessage.set(
        this.i18n.translate('admin.userUpdatedNotice', { name: action.user.displayName }),
      );
      this.usersResource.reload();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
      this.pendingAction.set(null);
    } finally {
      this.saving.set(false);
    }
  }
}
