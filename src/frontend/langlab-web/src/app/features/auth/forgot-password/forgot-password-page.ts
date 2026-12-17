import { Component, computed, inject, signal } from '@angular/core';
import { apply, form, FormField } from '@angular/forms/signals';
import { authFailure, authFieldError, emailRules, submitAuth } from '../auth-form';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout } from '../../../shared/ui/shell';
import { UiAlert, UiButton, UiField } from '../../../shared/ui';

@Component({
  selector: 'll-forgot-password-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, UiField, UiButton, UiAlert],
  templateUrl: './forgot-password-page.html',
})
export class ForgotPasswordPage {
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly submitting = computed(() => this.forgotForm().submitting() || this.forgotForm().pending());
  protected readonly sent = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly model = signal({ email: '' });
  protected readonly forgotForm = form(this.model, (path) => {
    apply(path.email, emailRules);
  });

  protected readonly emailError = computed(() => {
    return authFieldError(this.forgotForm.email(), this.i18n);
  });

  protected async onSubmit(event: Event): Promise<void> {
    await submitAuth(event, this.forgotForm, async () => {
      this.formError.set(null);
      this.traceId.set(null);
      try {
        await firstValueFrom(this.authApi.forgotPassword(this.model().email.trim()));
        this.sent.set(true);
      } catch (error: unknown) {
        if (isApiError(error)) {
          this.formError.set(authFailure(error, this.i18n));
          this.traceId.set(error.traceId);
        } else {
          this.formError.set(this.i18n.translate('common.errorGeneric'));
        }
      }
    });
  }
}
