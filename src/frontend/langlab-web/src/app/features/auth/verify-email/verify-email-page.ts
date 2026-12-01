import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { email as emailValidator, form, FormField, required } from '@angular/forms/signals';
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
  protected readonly resending = signal(false);
  protected readonly resendSent = signal(false);

  protected readonly resendModel = signal({ email: '' });
  protected readonly resendForm = form(this.resendModel, (path) => {
    required(path.email, { message: this.i18n.translate('auth.validationEmail') });
    emailValidator(path.email, { message: this.i18n.translate('auth.validationEmail') });
  });

  protected readonly emailError = computed(() => {
    const field = this.resendForm.email();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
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
    event.preventDefault();
    this.resendForm.email().markAsTouched();
    if (this.resendForm().invalid() || this.resending()) {
      return;
    }

    this.resending.set(true);
    try {
      await firstValueFrom(this.authApi.resendVerification(this.resendModel().email));
      this.resendSent.set(true);
    } finally {
      this.resending.set(false);
    }
  }
}
