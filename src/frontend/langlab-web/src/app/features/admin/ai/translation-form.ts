import { Component, inject, input, signal } from '@angular/core';
import { FieldTree, ReadonlyFieldTree, submit } from '@angular/forms/signals';
import { firstValueFrom, Observable } from 'rxjs';
import { ApiError, normalizeHttpError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert } from '../../../shared/ui';

export function fieldError(field: ReadonlyFieldTree<unknown>): string | null {
  return field().touched() ? field().errors()[0]?.message ?? null : null;
}

export function textError(text: string, limit: number, message: string) {
  return text.trim() && text.length <= limit ? null : { kind: 'text', message };
}

// Each form owns its own request and feedback. Keep field errors attached to the submitted draft.
export class TranslationAction {
  private readonly i18n = inject(I18nStore);
  readonly pending = signal(false);
  readonly problem = signal<ApiError | null>(null);
  readonly notice = signal('');

  async run(request: () => Observable<unknown>, notice: string): Promise<boolean> {
    if (this.pending()) return false;
    this.pending.set(true);
    this.problem.set(null);
    this.notice.set('');
    try {
      await firstValueFrom(request());
      this.notice.set(notice);
      return true;
    } catch (error) {
      this.problem.set(normalizeHttpError(error));
      return false;
    } finally {
      this.pending.set(false);
    }
  }

  async send<T extends object>(
    fields: FieldTree<T>, request: (data: T) => Observable<unknown>, notice: string,
    saved?: (draft: T) => void,
  ): Promise<void> {
    if (fields().submitting() || this.pending()) return;
    this.notice.set('');
    this.problem.set(null);
    await submit(fields, {
      onInvalid: field => field().errorSummary()[0]?.fieldTree().focusBoundControl(),
      action: async field => {
        const draft = field().value();
        if (await this.run(() => request(draft), notice)) {
          saved?.(draft);
          return;
        }
        if (field().value() !== draft) return;
        const errors = this.problem()?.fieldErrors ?? {};
        const controls = field as unknown as Record<string, ReadonlyFieldTree<unknown>>;
        const results = Object.keys(draft).flatMap(name => {
          const key = Object.keys(errors).find(k => k.split('.').pop()?.toLowerCase() === name.toLowerCase());
          if (!key || !errors[key]?.length) return [];
          return [{ kind: 'server', fieldTree: controls[name],
            message: this.i18n.translate(name === 'endpoint' ? 'translations.invalidEndpoint' : 'translations.invalid') }];
        });
        results[0]?.fieldTree().focusBoundControl();
        return results;
      },
    });
  }
}

@Component({
  selector: 'll-translation-feedback',
  imports: [UiAlert, TranslatePipe],
  template: `
    @if (action().problem(); as error) {
      <ll-alert tone="error" [message]="(error.status === 409 ? 'translations.conflict' : 'translations.failed') | t"
                [traceId]="error.traceId" />
    }
    @if (action().notice(); as message) {
      <p role="status" class="text-sm text-[var(--color-success)]">{{ message | t }}</p>
    }
  `,
})
export class TranslationFeedback {
  readonly action = input.required<TranslationAction>();
}
