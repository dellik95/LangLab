import { Component, computed, inject, signal } from '@angular/core';
import { form, FormField, minLength, required, validate } from '@angular/forms/signals';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { AuthApiService } from '../../../core/auth/auth-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { AuthSplitLayout, UiAlert, UiButton, UiField } from '../../../shared/ui';

const PASSWORD_MIN_LENGTH = 10;

@Component({
  selector: 'll-reset-password-page',
  imports: [RouterLink, FormField, TranslatePipe, AuthSplitLayout, UiField, UiButton, UiAlert],
  templateUrl: './reset-password-page.html',
})
export class ResetPasswordPage {
  private readonly route = inject(ActivatedRoute);
  private readonly authApi = inject(AuthApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly submitting = signal(false);
  protected readonly done = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly model = signal({ password: '', confirmPassword: '' });
  protected readonly resetForm = form(this.model, (path) => {
    required(path.password, { message: this.i18n.translate('auth.validationPasswordLength') });
    minLength(path.password, PASSWORD_MIN_LENGTH, {
      message: this.i18n.translate('auth.validationPasswordLength'),
    });
    validate(path.confirmPassword, ({ value, valueOf }) =>
      value() !== valueOf(path.password)
        ? { kind: 'mismatch', message: this.i18n.translate('auth.validationPasswordMismatch') }
        : null,
    );
  });

  protected readonly passwordError = computed(() => {
    const field = this.resetForm.password();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
  });

  protected readonly confirmError = computed(() => {
    const field = this.resetForm.confirmPassword();
    return field.touched() && field.invalid() ? (field.errors()[0]?.message ?? null) : null;
  });

  protected async onSubmit(event: Event): Promise<void> {
    event.preventDefault();
    this.resetForm.password().markAsTouched();
    this.resetForm.confirmPassword().markAsTouched();
    if (this.resetForm().invalid() || this.submitting()) {
      return;
    }

    const token = this.route.snapshot.queryParamMap.get('token') ?? '';
    if (!token) {
      this.formError.set(this.i18n.translate('auth.verifyError'));
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);
    this.traceId.set(null);
    try {
      await firstValueFrom(this.authApi.resetPassword(token, this.model().password));
      this.done.set(true);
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
