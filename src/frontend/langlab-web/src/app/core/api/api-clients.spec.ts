import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SystemOperationsApiService } from '../admin/system-operations-api.service';
import { KnowledgeApiService } from '../ai/knowledge-api.service';
import { ExternalLoginsApiService } from '../auth/external-logins-api.service';
import { MfaApiService } from '../auth/mfa-api.service';
import { LeaderboardApiService } from '../community/leaderboard-api.service';
import { ContentTranslationsApiService } from '../content/content-translations-api.service';
import { TaxonomyApiService } from '../content/taxonomy-api.service';
import { I18nStore } from '../i18n/i18n.store';
import { AchievementsApiService } from '../learning/achievements-api.service';
import { GrammarApiService } from '../learning/grammar-api.service';
import { PlacementApiService } from '../learning/placement-api.service';
import { SessionStore } from '../session/session.store';
import { TeamChallengesApiService } from '../teams/team-challenges-api.service';
import { TeamsApiService } from '../teams/teams-api.service';
import { API_BASE_URL } from './api-config';
import { localeAndAuthInterceptor } from './api-interceptors';

describe('HTTP contracts for feature clients', () => {
  const base = 'https://app.example.org/langlab';
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([localeAndAuthInterceptor])),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: base + '/' },
        { provide: I18nStore, useValue: { locale: () => 'uk' } },
        { provide: SessionStore, useValue: { accessToken: () => 'session' } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function capture(method: string, path: string) {
    const call = http.expectOne({ method, url: base + path });
    expect(call.request.headers.get('Accept-Language')).toBe('uk');
    expect(call.request.headers.get('Authorization')).toBe('Bearer session');
    call.flush({});
    return call.request;
  }

  it('keeps locale filters and placement answers on their own routes', () => {
    TestBed.inject(GrammarApiService).getGrammarTopic('a/b', 'es').subscribe();
    capture('GET', '/api/grammar/a%2Fb?language=es');
    TestBed.inject(AchievementsApiService).getTodayChallenges('fr').subscribe();
    capture('GET', '/api/me/challenges/today?language=fr');
    TestBed.inject(PlacementApiService).submitPlacementAnswer('attempt', 'question', 0).subscribe();
    expect(capture('POST', '/api/me/placement/attempt/answers').body)
      .toMatchObject({ questionId: 'question', selectedOptionIndex: 0, skipped: false });
  });

  it('preserves filters for taxonomy, translations and knowledge search', () => {
    TestBed.inject(TaxonomyApiService).listTaxonomyCourses('verbs', undefined, 'en').subscribe();
    capture('GET', '/api/admin/content/taxonomy-courses?category=verbs&locale=en');
    TestBed.inject(ContentTranslationsApiService).getTranslations('uk', 'course').subscribe();
    capture('GET', '/api/admin/content/translations?locale=uk&courseId=course');
    TestBed.inject(KnowledgeApiService).searchKnowledge('ser', 'es', 3).subscribe();
    capture('GET', '/api/ai/knowledge/search?query=ser&targetLanguage=es&topK=3');
  });

  it('keeps team membership and challenges separate from public rankings', () => {
    TestBed.inject(TeamsApiService).listMyTeams().subscribe();
    capture('GET', '/api/teams');
    TestBed.inject(TeamChallengesApiService).createTeamChallenge('a', 'Daily', 'xp', 100, 3).subscribe();
    expect(capture('POST', '/api/teams/a/challenges').body)
      .toEqual({ title: 'Daily', metric: 'xp', targetValue: 100, durationDays: 3 });
    TestBed.inject(LeaderboardApiService).getLeaderboard('weekly', 'team', 'es', 'a').subscribe();
    capture('GET', '/api/leaderboards?period=weekly&scope=team&targetLanguage=es&teamId=a');
  });

  it('sends MFA credentials and preserves setting version checks', () => {
    TestBed.inject(MfaApiService).verifyMfaLogin('challenge', '123456').subscribe();
    const login = capture('POST', '/api/auth/mfa/verify');
    expect(login.withCredentials).toBe(true);
    expect(login.body).toEqual({ challengeToken: 'challenge', code: '123456' });
    TestBed.inject(ExternalLoginsApiService).startOidc('google').subscribe();
    capture('POST', '/api/auth/oidc/google/start');
    TestBed.inject(SystemOperationsApiService).updateSystemSetting('a/b', 'on', 8).subscribe();
    expect(capture('PATCH', '/api/admin/system/settings/a%2Fb').body)
      .toEqual({ value: 'on', expectedVersion: 8 });
  });
});
