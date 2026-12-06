import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { email as emailValidator, form, FormField, required } from '@angular/forms/signals';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { ApiErrorKind, isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { DEFAULT_LOCALES } from '../../../core/constants/app.constants';
import { I18nStore, UiLocale } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { M4Wave12ApiService } from '../../../core/m4/m4-wave12-api.service';
import { AuthSessionDto, sanitizeLocalReturnUrl } from '../../../core/session/session.store';
import { SessionCoordinator } from '../../../core/session/session-coordinator.service';
import { AuthSplitLayout, UiAlert, UiButton, UiCheckbox, UiField, UiIcon, UiInput } from '../../../shared/ui';
import { GoogleSignInButton } from '../components/google-signin-button';

@Component({
  selector: 'll-login-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, GoogleSignInButton, UiCheckbox, UiField, UiButton, UiAlert, UiIcon, UiInput],
  templateUrl: './login-page.html',
})
export class LoginPage implements OnInit {
  private readonly authApi = inject(AuthApiService);
  private readonly mfaApi = inject(M4Wave12ApiService);
  private readonly sessionCoordinator = inject(SessionCoordinator);
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly showPassword = signal(false);
  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly mfaChallengeToken = signal<string | null>(null);
  protected readonly mfaCode = signal('');
  protected readonly returnUrl = computed(() => this.route.snapshot.queryParamMap.get('returnUrl'));

  ngOnInit(): void {
    const mfaToken = this.route.snapshot.queryParamMap.get('mfa_token');
    if (mfaToken) {
      this.mfaChallengeToken.set(mfaToken);
    }

    const oidcError = this.route.snapshot.queryParamMap.get('oidc_error');
    if (oidcError === 'google_not_configured') {
      this.formError.set(this.i18n.translate('auth.googleNotConfigured'));
    } else if (oidcError) {
      this.formError.set(this.i18n.translate('auth.googleSignInFailed'));
    }
  }

  protected readonly model = signal({
    email: '',
    password: '',
    rememberMe: false,
  });

  protected readonly loginForm = form(this.model, (path) => {
    required(path.email, { message: this.i18n.translate('auth.validationEmail') });
    emailValidator(path.email, { message: this.i18n.translate('auth.validationEmail') });
    required(path.password, { message: this.i18n.translate('auth.validationPasswordLength') });
  });

  protected readonly emailError = computed(() => {
    const field = this.loginForm.email();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
  });

  protected readonly passwordError = computed(() => {
    const field = this.loginForm.password();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
  });

  protected togglePasswordVisibility(): void {
    this.showPassword.update((v) => !v);
  }

  protected setRememberMe(checked: boolean): void {
    this.model.update((m) => ({ ...m, rememberMe: checked }));
  }

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    if (this.submitting()) {
      return;
    }

    this.loginForm.email().markAsTouched();
    this.loginForm.password().markAsTouched();
    this.formError.set(null);
    this.traceId.set(null);

    if (this.loginForm().invalid()) {
      return;
    }

    this.submitting.set(true);
    try {
      const value = this.model();
      const session = await firstValueFrom(
        this.authApi.login({
          email: value.email.trim(),
          password: value.password,
          rememberMe: value.rememberMe,
        }),
      );

      if (session.mfaRequired && session.mfaChallengeToken) {
        this.mfaChallengeToken.set(session.mfaChallengeToken);
        return;
      }

      await this.completeLoginSession(session);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.traceId.set(error.traceId);
        if (error.kind === ApiErrorKind.RateLimited) {
          this.formError.set(
            this.i18n.translate('common.errorRateLimited', {
              seconds: error.retryAfterSeconds ?? 60,
            }),
          );
        } else if (error.kind === ApiErrorKind.Unauthorized) {
          this.formError.set(this.i18n.translate('auth.invalidCredentials'));
        } else {
          this.formError.set(error.detail || this.i18n.translate('common.errorGeneric'));
        }
      } else {
        this.formError.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.submitting.set(false);
    }
  }

  protected async onVerifyMfa(event: Event): Promise<void> {
    event.preventDefault();
    const token = this.mfaChallengeToken();
    if (!token || !this.mfaCode().trim() || this.submitting()) return;

    this.submitting.set(true);
    this.formError.set(null);
    try {
      const session = await firstValueFrom(this.mfaApi.verifyMfaLogin(token, this.mfaCode().trim()));
      await this.completeLoginSession(session);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.traceId.set(error.traceId);
        this.formError.set(error.detail || this.i18n.translate('auth.invalidCredentials'));
      } else {
        this.formError.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.submitting.set(false);
    }
  }

  private async completeLoginSession(session: AuthSessionDto): Promise<void> {
    this.sessionCoordinator.establishOnlineSession(session);
    const userLocale: UiLocale =
      session.user.uiLocale === DEFAULT_LOCALES.en ? DEFAULT_LOCALES.en : DEFAULT_LOCALES.uk;
    this.i18n.setLocale(userLocale);

    const rawReturnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    const defaultDest = session.user.onboardingCompleted ? '/app' : '/app/onboarding';
    const destination = sanitizeLocalReturnUrl(rawReturnUrl, defaultDest);

    await this.router.navigateByUrl(destination);
  }
}
