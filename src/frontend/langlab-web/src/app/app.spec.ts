import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';

describe('App Shell Routing', () => {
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

  it('opens the lazy-loaded student shell on /app', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/app');
    expect(harness.routeNativeElement?.textContent).toContain('Student Workspace');
  });

  it('opens the lazy-loaded admin shell on /admin', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/admin');
    expect(harness.routeNativeElement?.textContent).toContain('Admin Console');
  });
});
