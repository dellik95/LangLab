import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API_ROUTES } from '../../../core/constants/app.constants';
import { RegisterPage } from './register-page';

describe('RegisterPage (#63)', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('does not submit when passwords do not match', () => {
    const fixture = TestBed.createComponent(RegisterPage);
    const httpTesting = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    setInput(el, '#reg-name', 'Olena');
    setInput(el, '#reg-email', 'olena@langlab.eu');
    setInput(el, '#reg-password', 'StrongPass123');
    setInput(el, '#reg-confirm-password', 'DifferentPass123');

    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    httpTesting.expectNone(API_ROUTES.authRegister);
    httpTesting.verify();
  });

  it('prevents duplicate POST on double-click while submitting', () => {
    const fixture = TestBed.createComponent(RegisterPage);
    const httpTesting = TestBed.inject(HttpTestingController);
    fixture.detectChanges();

    const el: HTMLElement = fixture.nativeElement;
    setInput(el, '#reg-name', 'Olena');
    setInput(el, '#reg-email', 'olena@langlab.eu');
    setInput(el, '#reg-password', 'StrongPass123');
    setInput(el, '#reg-confirm-password', 'StrongPass123');

    const formEl = el.querySelector('form')!;
    formEl.dispatchEvent(new Event('submit'));
    formEl.dispatchEvent(new Event('submit'));

    const req = httpTesting.expectOne(API_ROUTES.authRegister);
    expect(req.request.body.confirmPassword).toBeUndefined();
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
