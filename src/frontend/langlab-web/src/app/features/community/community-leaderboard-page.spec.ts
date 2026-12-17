import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { LeaderboardApiService } from '../../core/community/leaderboard-api.service';
import { TeamsApiService } from '../../core/teams/teams-api.service';
import { CommunityLeaderboardPage } from './community-leaderboard-page';

describe('leaderboard privacy', () => {
  it('keeps the user private until confirmed opt-in and handles zero participants', async () => {
    let opted = false;
    const preferences = () => of({ isOptedIn: opted, publicAlias: 'Learner', targetLanguage: 'es' });
    const api = {
      getLeaderboardPreference: preferences,
      updateLeaderboardPreference: vi.fn((_lang: string, value: boolean) => { opted = value; return preferences(); }),
      getLeaderboard: vi.fn(() => of({
        targetLanguage: 'es', currentUserLeague: '', isCurrentUserOptedIn: true, currentUserRank: 1,
        entries: [{ rank: 1, userId: 'u', isCurrentUser: true, publicAlias: 'Learner', periodXp: 0, league: '' }],
      })),
    };
    TestBed.configureTestingModule({ providers: [
      { provide: LeaderboardApiService, useValue: api }, { provide: TeamsApiService, useValue: { listMyTeams: () => of([]) } },
    ] });
    const fixture = TestBed.createComponent(CommunityLeaderboardPage);
    const page = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
    expect(page['board']()?.entries).toEqual([]);
    expect(page['board']()?.currentUserRank).toBeNull();
    page['optedIn'].set(true);
    expect(page['board']()?.entries).toEqual([]);
    await page['savePreference']();
    await fixture.whenStable();
    expect(page['board']()?.entries).toHaveLength(1);
    page['optedIn'].set(false);
    await page['savePreference']();
    await fixture.whenStable();
    expect(page['board']()?.entries).toEqual([]);
  });
});
