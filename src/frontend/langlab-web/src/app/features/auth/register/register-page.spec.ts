import { I18nStore } from '../../../core/i18n/i18n.store';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { LEGAL_DOCUMENT_VERSIONS } from '../../../core/auth/auth-api.service';
import { SESSION_API_ROUTES } from '../../../core/constants/app.constants';
import { RegisterPage } from './register-page';

describe('RegisterPage (#63, #109)', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('focuses the first invalid field after Enter and re-localizes the error', () => {
    const view = TestBed.createComponent(RegisterPage);
    const http = TestBed.inject(HttpTestingController);
    view.detectChanges();
    http.expectOne('/api/auth/oidc/providers').flush({});
    const el: HTMLElement = view.nativeElement;
    el.querySelector('form')!.requestSubmit();
    view.detectChanges();
    expect(document.activeElement).toBe(el.querySelector('#reg-name'));
    const i18n = TestBed.inject(I18nStore);
    i18n.setLocale('en');
    view.detectChanges();
    expect(el.textContent).toContain(i18n.translate('auth.validationDisplayName'));
    http.verify();
  });

  it('does not submit when passwords do not match or GDPR consent is unchecked', () => {
    const fixture = TestBed.createComponent(RegisterPage);
    const httpTesting = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    httpTesting.expectOne('/api/auth/oidc/providers').flush({ google: { provider: 'google', enabledByFlag: true, configured: false, ready: false } });

    const el: HTMLElement = fixture.nativeElement;
    setInput(el, '#reg-name', 'Olena');
    setInput(el, '#reg-email', 'olena@langlab.eu');
    setInput(el, '#reg-password', 'StrongPass123');
    setInput(el, '#reg-confirm-password', 'StrongPass123');

    // Consent not checked -> blocked
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    httpTesting.expectNone(SESSION_API_ROUTES.authRegister);

    // Mismatched password with consent checked -> blocked
    toggleCheckbox(el, '#reg-consent');
    setInput(el, '#reg-confirm-password', 'DifferentPass123');
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
    httpTesting.expectNone(SESSION_API_ROUTES.authRegister);

    httpTesting.verify();
  });

  it('prevents duplicate POST on double-click and submits GDPR consent versions', () => {
    const fixture = TestBed.createComponent(RegisterPage);
    const httpTesting = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    httpTesting.expectOne('/api/auth/oidc/providers').flush({ google: { provider: 'google', enabledByFlag: true, configured: false, ready: false } });

    const el: HTMLElement = fixture.nativeElement;
    setInput(el, '#reg-name', 'Olena');
    setInput(el, '#reg-email', 'olena@langlab.eu');
    setInput(el, '#reg-password', 'StrongPass123');
    setInput(el, '#reg-confirm-password', 'StrongPass123');
    toggleCheckbox(el, '#reg-consent');

    const formEl = el.querySelector('form')!;
    formEl.dispatchEvent(new Event('submit'));
    formEl.dispatchEvent(new Event('submit'));

    const req = httpTesting.expectOne(SESSION_API_ROUTES.authRegister);
    expect(req.request.body.confirmPassword).toBeUndefined();
    expect(req.request.body.acceptedPrivacyVersion).toBe(LEGAL_DOCUMENT_VERSIONS.privacy);
    expect(req.request.body.acceptedTermsVersion).toBe(LEGAL_DOCUMENT_VERSIONS.terms);
    expect(req.request.body.confirmedMinimumAge).toBe(true);
    req.flush({ status: 'Accepted', message: 'Queued' });
    fixture.detectChanges();

    httpTesting.verify();
  });
});

function setInput(root: HTMLElement, selector: string, value: string): void {
  const input = root.querySelector<HTMLInputElement>(selector)!;
  input.value = value;
  input.dispatchEvent(new Event('input'));
}

function toggleCheckbox(root: HTMLElement, selector: string): void {
  const box = root.querySelector<HTMLInputElement>(selector)!;
  box.click();
}
