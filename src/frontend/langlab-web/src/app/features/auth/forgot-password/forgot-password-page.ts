import { Component, computed, inject, signal } from '@angular/core';
import { email as emailValidator, form, FormField, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout, UiAlert, UiButton, UiField } from '../../../shared/ui';

@Component({
  selector: 'll-forgot-password-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, UiField, UiButton, UiAlert],
  templateUrl: './forgot-password-page.html',
})
export class ForgotPasswordPage {
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly submitting = signal(false);
  protected readonly sent = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly model = signal({ email: '' });
  protected readonly forgotForm = form(this.model, (path) => {
    required(path.email, { message: this.i18n.translate('auth.validationEmail') });
    emailValidator(path.email, { message: this.i18n.translate('auth.validationEmail') });
  });

  protected readonly emailError = computed(() => {
    const field = this.forgotForm.email();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
  });

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    this.forgotForm.email().markAsTouched();
    if (this.forgotForm().invalid() || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);
    this.traceId.set(null);
    try {
      await firstValueFrom(this.authApi.forgotPassword(this.model().email.trim()));
      this.sent.set(true);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.formError.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.formError.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.submitting.set(false);
    }
  }
}
