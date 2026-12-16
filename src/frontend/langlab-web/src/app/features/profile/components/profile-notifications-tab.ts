import { validZone, zoneOptions } from '../../../core/profile/timezone';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { rxResource } from '@angular/core/rxjs-interop';
import { form, FormField, submit, validate } from '@angular/forms/signals';
import { normalizeHttpError } from '../../../core/api/api-error.model';
import { rebaseDraft, toReminderDraft, toReminderRequest, validTime } from '../profile-draft';
import { BillingApiService, ReminderPreferenceDto } from '../../../core/billing/billing-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
} from '../../../shared/ui';

@Component({
  selector: 'll-profile-notifications-tab',
  imports: [FormField, TranslatePipe, UiAlert, UiButton, UiCard, UiCheckbox, UiField, UiIcon, UiInput, UiSelect],
  template: `
    @if (prefResource.error()) {
      <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
      <ll-button (clicked)="prefResource.reload()">{{ 'common.retry' | t }}</ll-button>
    }
    @if (baseline()) {
    <div class="space-y-5">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb | t: { email: recipient() }" [traceId]="traceId()" />
      }
      @if (lastUnsubscribePath(); as unsubPath) {
        <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-4 py-2.5 text-xs flex flex-wrap items-center justify-between gap-2">
          <span class="text-[var(--color-text-secondary)]">{{ 'forms.unsubscribe' | t }}</span>
          <a [href]="unsubPath" class="font-bold text-[var(--color-primary)] hover:underline">
            {{ unsubPath }}
          </a>
        </div>
      }

      <ll-card>
        <form novalidate class="space-y-4" (submit)="$event.preventDefault(); save()">
          <div class="flex items-center justify-between gap-2">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="bell" [size]="18" class="text-[var(--color-primary)]" />
              {{ 'reminders.title' | t }}
            </h2>
            <ll-button size="sm" variant="secondary" [loading]="sendingTest()" (clicked)="sendTestEmail()">
              <ll-icon name="mail" [size]="14" />
              {{ 'reminders.sendTestBtn' | t }}
            </ll-button>
          </div>

          <p class="text-xs text-[var(--color-text-secondary)]">
            {{ 'reminders.subtitle' | t }}
          </p>

          <div class="space-y-2.5">
            <div class="rounded-xl border border-[var(--color-border)] p-3">
              <ll-checkbox
                variant="switch"
                layout="between"
                [formField]="fields.emailEnabled"
                [label]="'reminders.emailOptIn' | t"
              />
            </div>

            <div class="rounded-xl border border-[var(--color-border)] p-3">
              <ll-checkbox
                variant="switch"
                layout="between"
                [formField]="fields.streakRiskEnabled"
                [label]="'reminders.streakRiskToggle' | t"
              />
            </div>

            <div class="rounded-xl border border-[var(--color-border)] p-3">
              <ll-checkbox
                variant="switch"
                layout="between"
                [formField]="fields.srsDueEnabled"
                [label]="'reminders.srsDueToggle' | t"
              />
            </div>
          </div>

          <ll-checkbox variant="switch" layout="between" [formField]="fields.pushEnabled" [label]="'forms.push' | t" />
          <div class="grid gap-3 sm:grid-cols-2">
            @for (key of times; track key) {
              <ll-field [label]="('forms.' + key) | t" [fieldId]="'rem-' + key"
                [errorMessage]="fields[key]().invalid() ? ('forms.time' | t) : null">
                <ll-input type="time" [formField]="fields[key]" />
              </ll-field>
            }

            <ll-field [label]="'reminders.timezone' | t" fieldId="rem-tz" [errorMessage]="fields.timezone().invalid() ? ('forms.zone' | t) : null">
              <ll-select inputId="rem-tz" [options]="timezoneOptions()" [formField]="fields.timezone" />
            </ll-field>
          </div>

          <div class="flex flex-wrap items-center gap-1.5">
            @for (day of allDays(); track day) {
              <button
                type="button"
                (click)="toggleDay(day)"
                [attr.aria-pressed]="draft().daysOfWeek.includes(day)"
                class="rounded-xl border px-3 py-1.5 text-xs font-bold transition-colors cursor-pointer"
                [class]="
                  draft().daysOfWeek.includes(day)
                    ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                    : 'border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-secondary)]'
                "
              >
                {{ ('forms.' + day) | t }}
              </button>
            }
          </div>

          @if (fields.daysOfWeek().invalid()) { <p role="alert">{{ 'forms.days' | t }}</p> }
          @if (conflict()) {
            <ll-button [loading]="prefResource.isLoading()" (clicked)="prefResource.reload()">{{ 'forms.rebase' | t }}</ll-button>
          }
          <div class="flex flex-wrap justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="secondary" [disabled]="saving()" (clicked)="cancel()">{{ 'common.cancel' | t }}</ll-button>
            <ll-button type="submit" [loading]="saving()" [disabled]="!dirty() || !fields().valid() || conflict()">
              <ll-icon name="check" [size]="15" /> {{ 'common.save' | t }}
            </ll-button>
          </div>
        </form>
      </ll-card>
    </div>
    } @else if (prefResource.isLoading()) { <p role="status">{{ 'common.loading' | t }}</p> }
  `,
})
export class ProfileNotificationsTab {
  private readonly api = inject(BillingApiService);
  protected readonly prefResource = rxResource({ stream: () => this.api.getReminderPreferences() });
  protected readonly baseline = signal<ReminderPreferenceDto | null>(null);
  protected readonly draft = signal(toReminderDraft());
  protected readonly times = ['preferredLocalTime', 'quietHoursStart', 'quietHoursEnd'] as const;
  protected readonly allDays = computed(() => this.baseline()?.availableDays ?? []);
  protected readonly timezoneOptions = computed(() => zoneOptions(this.draft().timezone));
  protected readonly dirty = computed(() =>
    JSON.stringify(this.draft()) !== JSON.stringify(toReminderDraft(this.baseline() ?? undefined)));
  protected readonly feedback = signal('');
  protected readonly traceId = signal<string | null>(null);
  protected readonly recipient = signal('');
  protected readonly feedbackTone = signal<'success' | 'error'>('success');
  protected readonly lastUnsubscribePath = signal<string | null>(null);
  protected readonly conflict = signal(false);
  protected readonly sendingTest = signal(false);
  protected readonly fields = form(this.draft, path => {
    for (const key of this.times) {
      validate(path[key], ({ value }) => validTime(value()) ? null : { kind: 'time' });
    }
    validate(path.quietHoursEnd, ({ value, valueOf }) => value() !== valueOf(path.quietHoursStart)
      ? null : { kind: 'period' });
    validate(path.timezone, ({ value }) => validZone(value()) ? null : { kind: 'timezone' });
    validate(path.daysOfWeek, ({ value }) => value().length && value().every(day => this.allDays().includes(day))
      ? null : { kind: 'days' });
  });
  protected readonly saving = computed(() => this.fields().submitting());

  constructor() {
    effect(() => {
      if (!this.prefResource.hasValue()) return;
      const next = this.prefResource.value();
      untracked(() => {
        const previous = this.baseline();
        if (previous && !this.conflict() && this.dirty()) return;
        this.apply(next, toReminderDraft(previous ?? next), previous ? this.draft() : toReminderDraft(next));
        this.feedback.set('');
      });
    });
  }

  private apply(next: ReminderPreferenceDto, previous: ReturnType<typeof toReminderDraft>, draft: ReturnType<typeof toReminderDraft>) {
    this.baseline.set(next);
    this.fields().reset(rebaseDraft(previous, draft, toReminderDraft(next)));
    this.conflict.set(false);
  }

  protected cancel(): void {
    this.fields().reset(toReminderDraft(this.baseline() ?? undefined));
    this.feedback.set('');
    if (this.conflict()) this.prefResource.reload();
  }

  protected toggleDay(day: string): void {
    const current = this.draft().daysOfWeek;
    this.fields.daysOfWeek().value.set(this.allDays().filter(code => code === day ? !current.includes(day) : current.includes(code)));
  }

  protected async save(): Promise<void> {
    const base = this.baseline();
    if (!base || this.conflict() || !this.dirty() || this.saving()) return;
    await submit(this.fields, { action: async field => {
      const current = field().value();
      this.feedback.set('');
      this.traceId.set(null);
      try {
        const next = await firstValueFrom(this.api.updateReminderPreferences(toReminderRequest(current, base)));
        this.apply(next, current, this.draft());
        this.feedbackTone.set('success');
        this.feedback.set('forms.saved');
      } catch (error) {
        const failure = normalizeHttpError(error);
        this.traceId.set(failure.traceId);
        this.feedbackTone.set('error');
        this.conflict.set(failure.status === 409);
        this.feedback.set(this.conflict() ? 'forms.conflict' : 'common.errorGeneric');
      }
    } });
  }

  protected async sendTestEmail(): Promise<void> {
    if (this.sendingTest()) return;
    this.sendingTest.set(true);
    this.traceId.set(null);
    this.feedback.set('');
    this.lastUnsubscribePath.set(null);
    try {
      const res = await firstValueFrom(this.api.sendTestReminder());
      this.feedbackTone.set('success');
      this.recipient.set(res.recipientEmail);
      this.feedback.set('forms.testSent');
      if (res.unsubscribeUrl) {
        try {
          const parsed = new URL(res.unsubscribeUrl);
          this.lastUnsubscribePath.set(parsed.pathname + parsed.search);
        } catch {
          this.lastUnsubscribePath.set(res.unsubscribeUrl);
        }
      }
    } catch {
      this.feedbackTone.set('error');
      this.feedback.set('forms.testFailed');
    } finally {
      this.sendingTest.set(false);
    }
  }
}
