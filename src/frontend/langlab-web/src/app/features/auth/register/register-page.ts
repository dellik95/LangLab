import { Component, computed, inject, signal } from '@angular/core';
import { apply, form, FormField, required, validate } from '@angular/forms/signals';
import { authFailure, authFieldError, emailRules, passwordRules, submitAuth } from '../auth-form';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService, LEGAL_DOCUMENT_VERSIONS } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout } from '../../../shared/ui/shell';
import { UiAlert, UiButton, UiCheckbox, UiField, UiFieldControl } from '../../../shared/ui';
import { GoogleSignInButton } from '../components/google-signin-button';


@Component({
  selector: 'll-register-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, GoogleSignInButton, UiCheckbox, UiField, UiFieldControl, UiButton, UiAlert],
  templateUrl: './register-page.html',
})
export class RegisterPage {
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly showPassword = signal(false);
  protected readonly submitting = computed(() => this.registerForm().submitting() || this.registerForm().pending());
  protected readonly submitted = signal(false);
  protected readonly requiresEmailVerification = signal(true);
  protected readonly resending = signal(false);
  protected readonly resendSuccess = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly serverFieldErrors = signal<Readonly<Record<string, readonly string[]>>>({});

  protected readonly model = signal({
    displayName: '',
    email: '',
    password: '',
    confirmPassword: '',
    acceptedConsent: false,
  });

  protected readonly registerForm = form(this.model, (path) => {
    apply(path.email, emailRules);
    apply(path, passwordRules);
    validate(path.displayName, ({ value }) => value().trim() ? null :
      { kind: 'required', message: 'auth.validationDisplayName' });
    required(path.acceptedConsent, { message: 'auth.validationConsent' });
  });

  protected readonly displayNameError = computed(() =>
    this.resolveFieldError('displayName', this.registerForm.displayName()),
  );
  protected readonly emailError = computed(() =>
    this.resolveFieldError('email', this.registerForm.email()),
  );
  protected readonly passwordError = computed(() =>
    this.resolveFieldError('password', this.registerForm.password()),
  );
  protected readonly confirmPasswordError = computed(() =>
    this.resolveFieldError('confirmPassword', this.registerForm.confirmPassword()),
  );
  protected readonly consentError = computed(() =>
    this.resolveFieldError('confirmedMinimumAge', this.registerForm.acceptedConsent()),
  );

  protected togglePasswordVisibility(): void {
    this.showPassword.update((v) => !v);
  }

  protected async onSubmit(event: Event): Promise<void> {
    await submitAuth(event, this.registerForm, async () => {
      this.formError.set(null);
      this.traceId.set(null);
      this.serverFieldErrors.set({});
      try {
        const value = this.model();
        const response = await firstValueFrom(
          this.authApi.register({
            email: value.email.trim(),
            password: value.password,
            displayName: value.displayName.trim(),
            uiLocale: this.i18n.locale(),
            acceptedPrivacyVersion: LEGAL_DOCUMENT_VERSIONS.privacy,
            acceptedTermsVersion: LEGAL_DOCUMENT_VERSIONS.terms,
            confirmedMinimumAge: value.acceptedConsent,
          }),
        );
        this.requiresEmailVerification.set(response.status !== 'Active');
        this.submitted.set(true);
      } catch (error: unknown) {
        if (isApiError(error)) {
          this.formError.set(authFailure(error, this.i18n));
          this.traceId.set(error.traceId);
          this.serverFieldErrors.set(error.fieldErrors);
          for (const key of ['displayName', 'email', 'password', 'acceptedConsent'] as const) {
            if (error.fieldErrors[key === 'acceptedConsent' ? 'confirmedMinimumAge' : key]) {
              this.registerForm[key]().focusBoundControl();
              break;
            }
          }
        } else {
          this.formError.set(this.i18n.translate('common.errorGeneric'));
        }
      }
    });
  }

  protected async onResend(): Promise<void> {
    if (this.resending()) {
      return;
    }

    this.resending.set(true);
    this.formError.set(null);
    this.resendSuccess.set(false);
    try {
      await firstValueFrom(this.authApi.resendVerification(this.model().email.trim()));
      this.resendSuccess.set(true);
    } catch (error) {
      this.formError.set(authFailure(error, this.i18n));
      this.traceId.set(isApiError(error) ? error.traceId : null);
    } finally {
      this.resending.set(false);
    }
  }

  private resolveFieldError(
    fieldName: string,
    fieldState: { touched: () => boolean; invalid: () => boolean; errors: () => readonly { message?: string }[] },
  ): string | null {
    const serverMsg = this.serverFieldErrors()[fieldName]?.[0];
    if (serverMsg) {
      return serverMsg;
    }
    return authFieldError(fieldState, this.i18n);
  }
}
