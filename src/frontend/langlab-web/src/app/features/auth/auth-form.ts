import { email, FieldTree, minLength, required, schema, submit, validate } from '@angular/forms/signals';
import { ApiErrorKind, normalizeHttpError } from '../../core/api/api-error.model';
import { I18nStore } from '../../core/i18n/i18n.store';

const PASSWORD_MIN_LENGTH = 10;
export const emailRules = schema<string>(path => {
  required(path, { message: 'auth.validationEmail' });
  email(path, { message: 'auth.validationEmail' });
});

export const passwordRules = schema<{ password: string; confirmPassword: string }>(path => {
  required(path.password, { message: 'auth.validationPasswordLength' });
  minLength(path.password, PASSWORD_MIN_LENGTH, { message: 'auth.validationPasswordLength' });
  required(path.confirmPassword, { message: 'auth.validationConfirmPassword' });
  validate(path.confirmPassword, ({ value, valueOf }) => value() === valueOf(path.password)
    ? null : { kind: 'mismatch', message: 'auth.validationPasswordMismatch' });
});

export function authFieldError(field: { touched(): boolean; errors(): readonly { message?: string }[] },
  i18n: InstanceType<typeof I18nStore>): string | null {
  const key = field.touched() && field.errors()[0]?.message;
  return key ? i18n.translate(key) : null;
}

export function authFailure(error: unknown, i18n: InstanceType<typeof I18nStore>): string {
  const failure = normalizeHttpError(error);
  if (failure.kind === ApiErrorKind.Unauthorized) return i18n.translate('auth.invalidCredentials');
  if (failure.kind === ApiErrorKind.RateLimited && failure.retryAfterSeconds !== null)
    return i18n.translate('common.errorRateLimited', { seconds: failure.retryAfterSeconds });
  return i18n.translate('common.errorGeneric');
}

export async function submitAuth<T>(event: Event, fields: FieldTree<T>, action: () => Promise<void>): Promise<void> {
  event.preventDefault();
  if (fields().submitting() || fields().pending()) return;
  await submit(fields, {
    onInvalid: field => field().errorSummary()[0]?.fieldTree().focusBoundControl(),
    action,
  });
}
