import { Component, computed, inject, signal } from '@angular/core';
import { email as emailValidator, form, FormField, minLength, required, validate } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService, LEGAL_DOCUMENT_VERSIONS } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout, UiAlert, UiButton, UiCheckbox, UiField } from '../../../shared/ui';
import { GoogleSignInButton } from '../components/google-signin-button';

const PASSWORD_MIN_LENGTH = 10;

@Component({
  selector: 'll-register-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, GoogleSignInButton, UiCheckbox, UiField, UiButton, UiAlert],
  templateUrl: './register-page.html',
})
export class RegisterPage {
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly showPassword = signal(false);
  protected readonly submitting = signal(false);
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
    required(path.displayName, { message: this.i18n.translate('auth.validationDisplayName') });
    required(path.email, { message: this.i18n.translate('auth.validationEmail') });
    emailValidator(path.email, { message: this.i18n.translate('auth.validationEmail') });
    required(path.password, { message: this.i18n.translate('auth.validationPasswordLength') });
    minLength(path.password, PASSWORD_MIN_LENGTH, {
      message: this.i18n.translate('auth.validationPasswordLength'),
    });
    validate(path.confirmPassword, ({ value, valueOf }) =>
      value() !== valueOf(path.password)
        ? { kind: 'mismatch', message: this.i18n.translate('auth.validationPasswordMismatch') }
        : null,
    );
    validate(path.acceptedConsent, ({ value }) =>
      value() ? null : { kind: 'consentRequired', message: this.i18n.translate('auth.validationConsent') },
    );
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

  protected setAcceptedConsent(checked: boolean): void {
    this.model.update((m) => ({ ...m, acceptedConsent: checked }));
    this.registerForm.acceptedConsent().markAsTouched();
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.submitting()) {
      return;
    }

    this.markAllTouched();
    this.formError.set(null);
    this.traceId.set(null);
    this.serverFieldErrors.set({});

    if (this.registerForm().invalid()) {
      return;
    }

    this.submitting.set(true);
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
        this.formError.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
        this.serverFieldErrors.set(error.fieldErrors);
      } else {
        this.formError.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.submitting.set(false);
    }
  }

  protected async onResend(): Promise<void> {
    if (this.resending()) {
      return;
    }

    this.resending.set(true);
    try {
      await firstValueFrom(this.authApi.resendVerification(this.model().email.trim()));
      this.resendSuccess.set(true);
    } finally {
      this.resending.set(false);
    }
  }

  private markAllTouched(): void {
    this.registerForm.displayName().markAsTouched();
    this.registerForm.email().markAsTouched();
    this.registerForm.password().markAsTouched();
    this.registerForm.confirmPassword().markAsTouched();
    this.registerForm.acceptedConsent().markAsTouched();
  }

  private resolveFieldError(
    fieldName: string,
    fieldState: { touched: () => boolean; invalid: () => boolean; errors: () => readonly { message?: string }[] },
  ): string | null {
    const serverMsg = this.serverFieldErrors()[fieldName]?.[0];
    if (serverMsg) {
      return serverMsg;
    }
    return fieldState.touched() && fieldState.invalid() ? (fieldState.errors()[0]?.message ?? null) : null;
  }
}
