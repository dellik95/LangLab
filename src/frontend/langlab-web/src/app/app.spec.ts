import { learningOptionsFixture } from './core/languages/learning-options.fixture';
import { provideHttpClient } from '@angular/common/http';
import { LanguageRegistryStore } from './core/languages/language-registry.store';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { App } from './app';
import { WordContextMenuService } from './shared/ui/word-context-menu/word-context-menu.service';
import { routes } from './app.routes';
import { IDENTITY_ROLES, SessionStore } from './core/session/session.store';

describe('App Shell Routing & Guards (#58, #68)', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('opens the lazy-loaded public shell on root route', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/');
    expect(harness.routeNativeElement?.textContent).toContain('LangLab');
  });

  it('redirects unauthenticated guest from /app to /auth/login with returnUrl', async () => {
    const store = TestBed.inject(SessionStore);
    store.clearSession();

    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/app');
    expect(harness.routeNativeElement?.querySelector('form')).not.toBeNull();
  });

  it('opens student shell for authenticated student and blocks /admin', async () => {
    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'jwt-student',
      expiresAtUtc: '2099-01-01T00:00:00Z',
      user: {
        id: 'u1',
        email: 'student@langlab.eu',
        displayName: 'Student',
        roles: [IDENTITY_ROLES.student],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
      },
    });

    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/app');
    expect(harness.routeNativeElement?.querySelector('ll-student-dashboard-page')).toBeTruthy();

    // Non-admin attempting /admin is redirected back to /app
    await harness.navigateByUrl('/admin');
    expect(harness.routeNativeElement?.querySelector('ll-student-dashboard-page')).toBeTruthy();
  });

  it('opens the internal translator with the selected Spanish word', async () => {
    TestBed.inject(LanguageRegistryStore);
    TestBed.tick();
    TestBed.inject(HttpTestingController).expectOne('/api/languages/options').flush(learningOptionsFixture);
    TestBed.inject(SessionStore).setSession({
      accessToken: 'jwt-student', expiresAtUtc: '2099-01-01T00:00:00Z',
      user: { id: 'u1', email: 'student@langlab.eu', displayName: 'Student',
        roles: [IDENTITY_ROLES.student], uiLocale: 'uk', activeTargetLanguage: 'es', onboardingCompleted: true },
    });
    const fixture = TestBed.createComponent(App);
    const menu = TestBed.inject(WordContextMenuService);
    menu.open({ word: 'perro', targetLanguage: 'es', contextSentence: 'perro', lessonId: null, x: 10, y: 10 });
    fixture.detectChanges();
    await expect.poll(() => {
      fixture.detectChanges();
      return !!fixture.nativeElement.querySelector('[role="menu"] a');
    }).toBe(true);
    const httpTesting = TestBed.inject(HttpTestingController);
    httpTesting.expectNone('/api/lexemes/lookup');
    const translateBtn = Array.from(
      fixture.nativeElement.querySelectorAll('[role="menu"] button'),
    ).find((b) => (b as HTMLElement).textContent?.includes('Перекласти') || (b as HTMLElement).textContent?.includes('Translate')) as HTMLButtonElement | undefined;
    expect(translateBtn).toBeTruthy();
    translateBtn!.click();
    fixture.detectChanges();
    const lookup = httpTesting.expectOne('/api/lexemes/lookup');
    expect(lookup.request.body).toMatchObject({ language: 'es', term: 'perro', locale: 'uk' });
    lookup.flush({ term: 'perro', lemma: 'perro', translation: 'собака', source: 'Course' });
    await fixture.whenStable();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="menu"]')?.textContent).toContain('собака');
    const link: HTMLAnchorElement = fixture.nativeElement.querySelector('[role="menu"] a');
    expect(link.getAttribute('href')).toBe('/app/ai/translator?text=perro&from=es&to=uk');
    link.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/app/ai/translator?text=perro&from=es&to=uk');
    expect(fixture.nativeElement.querySelector('ll-ai-translator-page textarea').value).toBe('perro');
  });

  it('opens admin shell for authenticated administrator', async () => {
    const store = TestBed.inject(SessionStore);
    store.setSession({
      accessToken: 'jwt-admin',
      expiresAtUtc: '2099-01-01T00:00:00Z',
      user: {
        id: 'a1',
        email: 'admin@langlab.eu',
        displayName: 'Admin',
        roles: [IDENTITY_ROLES.administrator],
        uiLocale: 'uk',
        activeTargetLanguage: 'es',
        onboardingCompleted: true,
      },
    });

    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/admin');
    expect(harness.routeNativeElement?.querySelector('aside')).not.toBeNull();

    // Public landing must NEVER render an Admin Console link even for signed-in admins
    await harness.navigateByUrl('/');
    expect(harness.routeNativeElement?.querySelector('header a[href="/admin"]')).toBeNull();
  });
});
