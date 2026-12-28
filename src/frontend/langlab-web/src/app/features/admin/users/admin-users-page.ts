import { Component, computed, inject, resource, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { IDENTITY_ROLES, SessionStore } from '../../../core/session/session.store';
import {
  BadgeTone,
  PillOption,
  UiAlert,
  UiBadge,
  UiButton,
  UiDataTable,
  UiIcon,
  UiInput,
  UiPageHeader,
  UiPillFilter,
  UiStatCard,
  type UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import { UserAvatar } from '../../../shared/ui/shell';
import { AdminRolesPage } from '../roles/admin-roles-page';
import { AdminUsersApiService, UserStatusValue } from './admin-users-api.service';

const DEFAULT_PAGE_SIZE = 20;
const VALID_TABS = new Set(['users', 'roles']);

@Component({
  selector: 'll-admin-users-page',
  imports: [
    AdminRolesPage,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiDataTable,
    UiIcon,
    UiInput,
    UiPageHeader,
    UiPillFilter,
    UiStatCard,
    UiTabs,
    UserAvatar,
  ],
  templateUrl: './admin-users-page.html',
})
export class AdminUsersPage {
  private readonly api = inject(AdminUsersApiService);
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly sessionStore = inject(SessionStore);

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly activeTab = computed(() => {
    if (!this.sessionStore.isAdmin()) return 'users';
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'users';
  });

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'users', label: this.i18n.translate('nav.adminUsers'), iconName: 'users' },
    { id: 'roles', label: this.i18n.translate('nav.adminRoles'), iconName: 'shield' },
  ]);

  protected readonly searchText = signal('');
  protected readonly statusFilter = signal('');
  protected readonly page = signal(1);

  protected readonly statusOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('common.all') },
    { value: 'Active', label: this.i18n.translate('admin.userActive') },
    { value: 'Pending', label: this.i18n.translate('admin.userPending') },
    { value: 'Blocked', label: this.i18n.translate('admin.userBlocked') },
  ]);

  protected readonly usersResource = resource({
    params: () =>
      this.activeTab() === 'users'
        ? {
            search: this.searchText().trim() || null,
            status: (this.statusFilter() || null) as UserStatusValue | null,
            page: this.page(),
            pageSize: DEFAULT_PAGE_SIZE,
          }
        : undefined,
    loader: ({ params }) => firstValueFrom(this.api.queryUsers(params)),
  });

  protected readonly items = computed(() => this.usersResource.value()?.items ?? []);
  protected readonly totalPages = computed(() => this.usersResource.value()?.totalPages ?? 1);
  protected readonly totalUsersCount = computed(() => this.usersResource.value()?.totalCount ?? 0);
  protected readonly activeCount = computed(
    () => this.items().filter((u) => u.status === 'Active').length,
  );
  protected readonly pendingCount = computed(
    () => this.items().filter((u) => u.status === 'Pending').length,
  );
  protected readonly adminCount = computed(
    () => this.items().filter((u) => u.role === IDENTITY_ROLES.administrator).length,
  );

  protected selectTab(tab: string): void {
    if (!VALID_TABS.has(tab)) return;
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParamsHandling: 'merge',
      queryParams: { tab: tab === 'users' ? null : tab },
    });
  }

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
}
