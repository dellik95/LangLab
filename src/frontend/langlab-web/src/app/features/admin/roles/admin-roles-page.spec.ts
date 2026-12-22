import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { AdminUsersApiService } from '../users/admin-users-api.service';
import { AdminRolesPage } from './admin-roles-page';

it('renders server permissions and only offers staff roles from the current overview', async () => {
  const grantScopedRole = vi.fn(() => of({}));
  const api = {
    queryUsers: () => of({ items: [{ id: 'alice', displayName: 'Alice' }] }),
    getRolesOverview: () => of({
      roles: [
        { code: 'Student', name: 'Learner', isStaff: false },
        { code: 'Curator', name: 'Content curator', isStaff: true, review: true },
      ],
      scopeTypes: ['Language'], assignments: [],
    }),
    grantScopedRole,
  };
  TestBed.configureTestingModule({ providers: [
    provideRouter([]), { provide: AdminUsersApiService, useValue: api },
    { provide: LanguageRegistryStore, useValue: {
      languageOptions: signal([{ value: 'de', label: 'Deutsch' }]), languageSelection: () => signal('de'),
    } },
  ] });
  const fixture = TestBed.createComponent(AdminRolesPage);
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  const element: HTMLElement = fixture.nativeElement;
  const rows = element.querySelectorAll('tbody tr');
  expect(rows.length).toBe(2);
  expect(rows[1].textContent).toContain('Curator');
  expect(rows[1].querySelectorAll('td')[2].textContent).toContain('✓');
  element.querySelector<HTMLButtonElement>('ll-page-header button')!.click();
  fixture.detectChanges();
  const form = element.querySelector('form')!;
  form.dispatchEvent(new Event('submit'));
  expect(grantScopedRole).not.toHaveBeenCalled();
  for (const [id, label] of [['role-user', 'Alice'], ['role-code', 'Content curator']]) {
    form.querySelector<HTMLButtonElement>('#' + id)!.click();
    fixture.detectChanges();
    const options = form.querySelectorAll<HTMLButtonElement>('[role="option"]');
    expect(options.length).toBe(1);
    expect(options[0].textContent).toContain(label);
    options[0].click();
    fixture.detectChanges();
  }
  form.dispatchEvent(new Event('submit'));
  await fixture.whenStable();
  expect(grantScopedRole).toHaveBeenCalledWith('alice', {
    roleCode: 'Curator', scopeType: 'Language', scopeId: 'de',
  });
});
