import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { apply, form, FormField } from '@angular/forms/signals';
import { authFieldError, emailRules, submitAuth } from '../auth-form';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiButton, UiCard, UiField, UiStateBox } from '../../../shared/ui';

type VerifyState = 'pending' | 'success' | 'error';

@Component({
  selector: 'll-verify-email-page',
  imports: [RouterLink, FormField, TranslatePipe, UiCard, UiAlert, UiStateBox, UiField, UiButton],
  templateUrl: './verify-email-page.html',
})
export class VerifyEmailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly state = signal<VerifyState>('pending');
  protected readonly traceId = signal<string | null>(null);
  protected readonly resending = computed(() => this.resendForm().submitting() || this.resendForm().pending());
  protected readonly resendFailed = signal(false);
  protected readonly resendSent = signal(false);

  protected readonly resendModel = signal({ email: '' });
  protected readonly resendForm = form(this.resendModel, (path) => {
    apply(path.email, emailRules);
  });

  protected readonly emailError = computed(() => {
    return authFieldError(this.resendForm.email(), this.i18n);
  });

  async ngOnInit(): Promise<void> {
    const token = this.route.snapshot.queryParamMap.get('token') ?? '';
    if (!token) {
      this.state.set('error');
      return;
    }

    try {
      await firstValueFrom(this.authApi.verifyEmail(token));
      this.state.set('success');
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.traceId.set(error.traceId);
      }
      this.state.set('error');
    }
  }

  protected async onResend(event: Event): Promise<void> {
    await submitAuth(event, this.resendForm, async () => {
      this.resendFailed.set(false);
      this.resendSent.set(false);
      try {
        await firstValueFrom(this.authApi.resendVerification(this.resendModel().email.trim()));
        this.resendSent.set(true);
      } catch (error) {
        this.resendFailed.set(true);
        this.traceId.set(isApiError(error) ? error.traceId : null);
      }
    });
  }
}
