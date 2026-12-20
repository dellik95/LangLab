import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { TeamsApiService } from '../../core/teams/teams-api.service';
import { TeamCourses } from '../../core/teams/team-courses';
import { TeamChallengesApiService } from '../../core/teams/team-challenges-api.service';
import { SessionStore } from '../../core/session/session.store';
import { TeamsPage } from './teams-page';

function setup(isReadOnly = false) {
  const teams = [
    { id: 'one', name: 'First', targetLanguage: 'es', myRole: 'Owner' },
    { id: 'two', name: 'Second', targetLanguage: 'de', myRole: 'Student' },
  ];
  const pending = new Subject<unknown>();
  const courses = new Subject<unknown[]>();
  const api = {
    listMyTeams: vi.fn(() => of(teams)),
    getTeamProgress: (id: string) => of({ team: teams.find(t => t.id === id), members: [], assignments: [],
      isReadOnly, totalPeriodXp: 0, totalCompletedLessons: 0 }),
    createInvite: vi.fn(() => pending),
    acceptInvite: vi.fn().mockReturnValueOnce(of(teams[1])).mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 }))),
  };
  TestBed.configureTestingModule({ providers: [
    { provide: TeamsApiService, useValue: api },
    { provide: TeamCourses, useValue: { forLanguage: () => courses } },
    { provide: TeamChallengesApiService, useValue: { listTeamChallenges: () => of([]) } },
  ] });
  TestBed.inject(SessionStore).setSession({
    accessToken: 'test', expiresAtUtc: '', user: {
      id: 'u', email: 'test@example.com', displayName: 'Student', uiLocale: 'uk',
      activeTargetLanguage: 'es', roles: ['Student'], planCode: 'team', entitlements: { 'team.manage': true }, onboardingCompleted: true,
    },
  });
  const fixture = TestBed.createComponent(TeamsPage);
  fixture.detectChanges();
  return { fixture, page: fixture.componentInstance, pending, api, courses };
}

describe('team ownership', () => {
  it('keeps progress visible and hides all team writes while the owner is downgraded', async () => {
    const { fixture, page, courses } = setup(true);
    await fixture.whenStable();
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    expect(page['progress']()?.isReadOnly).toBe(true);
    expect(root.querySelector('ll-team-members')).not.toBeNull();
    expect(root.querySelector('ll-team-invite, ll-team-assignments button, ll-team-challenges input')).toBeNull();
    expect(courses.observed).toBe(false);
  });

  it('cancels the previous course list, removes permissions and discards a late invitation', async () => {
    const { fixture, page, pending, api, courses } = setup();
    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(courses.observed).toBe(true);
    });
    const root: HTMLElement = fixture.nativeElement;
    const input = root.querySelector<HTMLInputElement>('ll-team-invite input')!;
    input.value = 'new@example.com';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    root.querySelector<HTMLButtonElement>('ll-team-invite button')!.click();
    expect(api.createInvite).toHaveBeenCalledWith('one', 'new@example.com');
    page['selectTeam']('two');
    fixture.detectChanges();
    await fixture.whenStable();
    expect(courses.observed).toBe(false);
    pending.next({ rawToken: 'old-token' });
    expect(page['progress']()?.team.id).toBe('two');
    expect(root.querySelector('ll-team-invite')).toBeNull();
    expect(root.querySelector('ll-team-assignments ll-select')).toBeNull();
    expect(root.textContent).not.toContain('old-token');
  });

  it('ignores a double submit and refreshes membership on a repeated invitation', async () => {
    const { fixture, page, api, courses } = setup();
    courses.next([]);
    courses.complete();
    await fixture.whenStable();
    page['acceptToken'].set('invitation');
    await Promise.all([page['acceptInvite'](), page['acceptInvite']()]);
    expect(api.acceptInvite).toHaveBeenCalledTimes(1);
    expect(page['acceptToken']()).toBe('');
    page['acceptToken'].set('invitation');
    await page['acceptInvite']();
    await fixture.whenStable();
    expect(page['feedbackTone']()).toBe('error');
    expect(page['activeTeamId']()).toBe('two');
    expect(page['teams']()).toHaveLength(2);
  });
});
