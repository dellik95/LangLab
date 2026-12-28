import { ApplicationRef, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { BillingApiService } from '../../../core/billing/billing-api.service';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { SessionStore } from '../../../core/session/session.store';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { AdminUserDetailPage } from './admin-user-detail-page';
import { AdminUsersApiService } from './admin-users-api.service';

it('supports plan updates and scoped role grants directly on the user detail page', async () => {
  const userId = 'u-target';
  const detailPayload = {
    id: userId,
    email: 'learner@example.com',
    displayName: 'Maria',
    status: 'Active' as const,
    planCode: 'free',
    uiLocale: 'uk',
    activeTargetLanguage: 'es',
    timezone: 'Europe/Kyiv',
    credentialsVersion: 3,
    createdAtUtc: '2026-12-01T10:00:00Z',
    emailConfirmedAtUtc: '2026-12-01T10:05:00Z',
    scopedRoles: [
      { id: 'sr-1', roleCode: 'Student', roleName: 'Student', scopeType: 'Global', scopeId: null },
    ],
    languageProfiles: [],
    activeSessions: [],
    recentAuditLogs: [],
  };

  const updateUser = vi.fn(() => of({ ...detailPayload, planCode: 'pro', role: 'Student' }));
  const grantScopedRole = vi.fn(() => of({}));
  const api = {
    getUserDetail: vi.fn(() => of(detailPayload)),
    updateUser,
    grantScopedRole,
    revokeScopedRole: vi.fn(() => of(void 0)),
    revokeUserSessions: vi.fn(() => of({ revokedCount: 0 })),
    getRolesOverview: vi.fn(() =>
      of({
        roles: [
          { id: 'r1', code: 'Student', name: 'Student', isStaff: false, edit: false, review: false, publish: false, support: false, admin: false },
          { id: 'r2', code: 'ContentAuthor', name: 'Content Author', isStaff: true, edit: true, review: false, publish: false, support: false, admin: false },
        ],
        scopeTypes: ['Global', 'Language', 'Course'],
        assignments: [],
      }),
    ),
  };

  TestBed.configureTestingModule({
    imports: [AdminUserDetailPage],
    providers: [
      provideRouter([]),
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: convertToParamMap({ id: userId }) } },
      },
      { provide: AdminUsersApiService, useValue: api },
      {
        provide: BillingApiService,
        useValue: {
          getPlans: () =>
            of([
              { code: 'free', name: 'Free' },
              { code: 'pro', name: 'Pro' },
            ]),
        },
      },
      {
        provide: AdminCoursesApiService,
        useValue: { queryCourses: () => of({ items: [], totalCount: 0, page: 1, pageSize: 100, totalPages: 1 }) },
      },
      {
        provide: LanguageRegistryStore,
        useValue: {
          languageOptions: signal([{ value: 'es', label: 'Español (es)' }]),
          languageSelection: () => signal('es'),
        },
      },
      {
        provide: SessionStore,
        useValue: {
          isAdmin: signal(true),
          user: signal({ id: 'u-admin', email: 'admin@example.com', displayName: 'Admin' }),
        },
      },
    ],
  });

  const fixture = TestBed.createComponent(AdminUserDetailPage);
  const stabilize = async () => {
    fixture.detectChanges();
    await TestBed.inject(ApplicationRef).whenStable();
    fixture.detectChanges();
  };
  await stabilize();

  const text = fixture.nativeElement.textContent as string;
  expect(text).toContain('Maria');
  expect(text).toContain('learner@example.com');

  // Verify plan change directly from User Detail
  const cmp = fixture.componentInstance as unknown as {
    selectedPlanCode: { set: (v: string) => void };
    savePlan: () => Promise<void>;
    openGrantRoleModal: () => void;
    selectedRoleCode: { set: (v: string) => void };
    onGrantRole: (e: Event) => Promise<void>;
  };
  cmp.selectedPlanCode.set('pro');
  await cmp.savePlan();
  expect(updateUser).toHaveBeenCalledWith(userId, {
    planCode: 'pro',
    expectedCredentialsVersion: 3,
  });

  // Verify scoped role grant directly from User Detail (without re-selecting user)
  cmp.openGrantRoleModal();
  await stabilize();
  cmp.selectedRoleCode.set('ContentAuthor');
  await cmp.onGrantRole(new Event('submit'));
  expect(grantScopedRole).toHaveBeenCalledWith(userId, {
    roleCode: 'ContentAuthor',
    scopeType: 'Language',
    scopeId: 'es',
  });
});
