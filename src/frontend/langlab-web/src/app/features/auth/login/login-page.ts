import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { apply, form, FormField, required, validate } from '@angular/forms/signals';
import { authFailure, authFieldError, emailRules, submitAuth } from '../auth-form';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { MfaApiService } from '../../../core/auth/mfa-api.service';
import { AuthSessionDto, sanitizeLocalReturnUrl, STAFF_ROLES } from '../../../core/session/session.store';
import { SessionCoordinator } from '../../../core/session/session-coordinator.service';
import { AuthSplitLayout } from '../../../shared/ui/shell';
import { UiAlert, UiButton, UiCheckbox, UiField, UiFieldControl, UiIcon, UiInput } from '../../../shared/ui';
import { GoogleSignInButton } from '../components/google-signin-button';

@Component({
  selector: 'll-login-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, GoogleSignInButton, UiCheckbox, UiField, UiFieldControl, UiButton, UiAlert, UiIcon, UiInput],
  templateUrl: './login-page.html',
})
export class LoginPage implements OnInit {
  private readonly authApi = inject(AuthApiService);
  private readonly mfaApi = inject(MfaApiService);
  private readonly sessionCoordinator = inject(SessionCoordinator);
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly showPassword = signal(false);
  protected readonly submitting = computed(() => this.loginForm().submitting() || this.loginForm().pending());
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly mfaChallengeToken = signal<string | null>(null);
  private readonly mfaModel = signal({ code: '' });
  protected readonly mfaForm = form(this.mfaModel, path => {
    validate(path.code, ({ value }) => value().trim() ? null : { kind: 'required', message: 'forms.code' });
  });
  protected readonly mfaError = computed(() => authFieldError(this.mfaForm.code(), this.i18n));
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
    apply(path.email, emailRules);
    required(path.password, { message: 'auth.validationPasswordLength' });
  });

  protected readonly emailError = computed(() => {
    return authFieldError(this.loginForm.email(), this.i18n);
  });

  protected readonly passwordError = computed(() => {
    return authFieldError(this.loginForm.password(), this.i18n);
  });

  protected togglePasswordVisibility(): void {
    this.showPassword.update((v) => !v);
  }

  protected async onSubmit(event: Event): Promise<void> {
    await submitAuth(event, this.loginForm, async () => {
      this.formError.set(null);
      this.traceId.set(null);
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
      } catch (error) {
        this.traceId.set(isApiError(error) ? error.traceId : null);
        this.formError.set(authFailure(error, this.i18n));
      }
    });
  }

  protected async onVerifyMfa(event: Event): Promise<void> {
    await submitAuth(event, this.mfaForm, async () => {
      const token = this.mfaChallengeToken();
      if (!token) return;
      this.formError.set(null);
      this.traceId.set(null);
      try {
        const session = await firstValueFrom(this.mfaApi.verifyMfaLogin(token, this.mfaModel().code.trim()));
        await this.completeLoginSession(session);
      } catch (error) {
        this.traceId.set(isApiError(error) ? error.traceId : null);
        this.formError.set(authFailure(error, this.i18n));
      }
    });
  }

  private async completeLoginSession(session: AuthSessionDto): Promise<void> {
    this.sessionCoordinator.establishOnlineSession(session);
    const rawReturnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    const isStaff = session.user.roles.some((role) =>
      STAFF_ROLES.some((staffRole) => staffRole.toLowerCase() === role.toLowerCase()),
    );
    const defaultDest = isStaff
      ? '/admin'
      : session.user.onboardingCompleted
        ? '/app'
        : '/app/onboarding';
    const destination = sanitizeLocalReturnUrl(rawReturnUrl, defaultDest);

    await this.router.navigateByUrl(destination);
  }
}
