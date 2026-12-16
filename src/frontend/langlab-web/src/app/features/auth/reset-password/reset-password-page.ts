import { Component, computed, inject, signal } from '@angular/core';
import { apply, form, FormField } from '@angular/forms/signals';
import { authFailure, authFieldError, passwordRules, submitAuth } from '../auth-form';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout } from '../../../shared/ui/shell';
import { UiAlert, UiButton, UiField } from '../../../shared/ui';


@Component({
  selector: 'll-reset-password-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, UiField, UiButton, UiAlert],
  templateUrl: './reset-password-page.html',
})
export class ResetPasswordPage {
  private readonly route = inject(ActivatedRoute);
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly submitting = computed(() => this.resetForm().submitting() || this.resetForm().pending());
  protected readonly done = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly model = signal({ password: '', confirmPassword: '' });
  protected readonly resetForm = form(this.model, (path) => {
    apply(path, passwordRules);
  });

  protected readonly passwordError = computed(() => {
    return authFieldError(this.resetForm.password(), this.i18n);
  });

  protected readonly confirmError = computed(() => {
    return authFieldError(this.resetForm.confirmPassword(), this.i18n);
  });

  protected async onSubmit(event: Event): Promise<void> {
    await submitAuth(event, this.resetForm, async () => {
      const token = this.route.snapshot.queryParamMap.get('token') ?? '';
      if (!token) {
        this.formError.set(this.i18n.translate('auth.verifyError'));
        return;
      }

      this.formError.set(null);
      this.traceId.set(null);
      try {
        await firstValueFrom(this.authApi.resetPassword(token, this.model().password));
        this.done.set(true);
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
