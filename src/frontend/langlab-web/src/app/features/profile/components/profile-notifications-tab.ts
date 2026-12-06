import { Component, effect, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { BillingApiService } from '../../../core/billing/billing-api.service';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
} from '../../../shared/ui';

@Component({
  selector: 'll-profile-notifications-tab',
  imports: [TranslatePipe, UiAlert, UiButton, UiCard, UiField, UiIcon, UiInput, UiSelect],
  template: `
    <div class="space-y-5">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }
      @if (lastUnsubscribePath(); as unsubPath) {
        <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-4 py-2.5 text-xs flex flex-wrap items-center justify-between gap-2">
          <span class="text-[var(--color-text-secondary)]">RFC 8058 One-Click Unsubscribe:</span>
          <a [href]="unsubPath" class="font-bold text-[var(--color-primary)] hover:underline">
            {{ unsubPath }}
          </a>
        </div>
      }

      <ll-card>
        <div class="space-y-4">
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
            <label class="flex items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] p-3 cursor-pointer">
              <span class="text-sm font-semibold text-[var(--color-text-primary)]">{{ 'reminders.emailOptIn' | t }}</span>
              <input
                type="checkbox"
                [checked]="emailEnabled()"
                (change)="emailEnabled.set($any($event.target).checked)"
                class="h-4 w-4 accent-[var(--color-primary)]"
              />
            </label>

            <label class="flex items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] p-3 cursor-pointer">
              <span class="text-sm font-semibold text-[var(--color-text-primary)]">{{ 'reminders.streakRiskToggle' | t }}</span>
              <input
                type="checkbox"
                [checked]="streakRiskEnabled()"
                (change)="streakRiskEnabled.set($any($event.target).checked)"
                class="h-4 w-4 accent-[var(--color-primary)]"
              />
            </label>

            <label class="flex items-center justify-between gap-3 rounded-xl border border-[var(--color-border)] p-3 cursor-pointer">
              <span class="text-sm font-semibold text-[var(--color-text-primary)]">{{ 'reminders.srsDueToggle' | t }}</span>
              <input
                type="checkbox"
                [checked]="srsDueEnabled()"
                (change)="srsDueEnabled.set($any($event.target).checked)"
                class="h-4 w-4 accent-[var(--color-primary)]"
              />
            </label>
          </div>

          <div class="grid gap-3 sm:grid-cols-2">
            <ll-field [label]="'reminders.preferredTime' | t" fieldId="rem-time">
              <ll-input inputId="rem-time" type="time" [(value)]="preferredTime" />
            </ll-field>

            <ll-field [label]="'reminders.timezone' | t" fieldId="rem-tz">
              <ll-select inputId="rem-tz" [options]="timezoneOptions" [(value)]="timezone" />
            </ll-field>
          </div>

          <div class="flex flex-wrap items-center gap-1.5">
            @for (day of allDays; track day) {
              <button
                type="button"
                (click)="toggleDay(day)"
                [attr.aria-pressed]="selectedDays().includes(day)"
                class="rounded-xl border px-3 py-1.5 text-xs font-bold transition-colors cursor-pointer"
                [class]="
                  selectedDays().includes(day)
                    ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)] text-[var(--color-primary)]'
                    : 'border-[var(--color-border)] bg-[var(--color-surface-card)] text-[var(--color-text-secondary)]'
                "
              >
                {{ day }}
              </button>
            }
          </div>

          <div class="flex justify-end pt-2 border-t border-[var(--color-border)]">
            <ll-button variant="primary" [loading]="saving()" (clicked)="save()">
              <ll-icon name="check" [size]="15" />
              {{ 'common.save' | t }}
            </ll-button>
          </div>
        </div>
      </ll-card>
    </div>
  `,
})
export class ProfileNotificationsTab {
  private readonly api = inject(BillingApiService);

  protected readonly allDays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'] as const;
  protected readonly timezoneOptions: readonly UiSelectOption[] = [
    { value: 'Europe/Kyiv', label: 'Europe/Kyiv (EET)' },
    { value: 'Europe/Warsaw', label: 'Europe/Warsaw (CET)' },
    { value: 'Europe/Berlin', label: 'Europe/Berlin (CET)' },
    { value: 'Europe/Madrid', label: 'Europe/Madrid (CET)' },
    { value: 'Europe/London', label: 'Europe/London (GMT)' },
    { value: 'UTC', label: 'UTC' },
  ];

  protected readonly emailEnabled = signal(false);
  protected readonly pushEnabled = signal(false);
  protected readonly streakRiskEnabled = signal(true);
  protected readonly srsDueEnabled = signal(true);
  protected readonly preferredTime = signal('19:00');
  protected readonly timezone = signal('Europe/Kyiv');
  protected readonly selectedDays = signal<string[]>(['Mon', 'Tue', 'Wed', 'Thu', 'Fri']);
  protected readonly quietStart = signal('22:00');
  protected readonly quietEnd = signal('08:00');

  protected readonly saving = signal(false);
  protected readonly sendingTest = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  protected readonly lastUnsubscribePath = signal<string | null>(null);

  private readonly prefResource = resource({
    loader: () => firstValueFrom(this.api.getReminderPreferences()),
  });

  constructor() {
    effect(() => {
      const pref = this.prefResource.value();
      if (pref) {
        this.emailEnabled.set(pref.emailEnabled);
        this.pushEnabled.set(pref.pushEnabled);
        this.streakRiskEnabled.set(pref.streakRiskEnabled);
        this.srsDueEnabled.set(pref.srsDueEnabled);
        this.preferredTime.set(pref.preferredLocalTime);
        this.timezone.set(pref.timezone);
        this.selectedDays.set([...pref.daysOfWeek]);
        this.quietStart.set(pref.quietHoursStart);
        this.quietEnd.set(pref.quietHoursEnd);
      }
    });
  }

  protected toggleDay(day: string): void {
    this.selectedDays.update((curr) =>
      curr.includes(day) ? curr.filter((d) => d !== day) : [...curr, day],
    );
  }

  protected async save(): Promise<void> {
    this.saving.set(true);
    this.feedback.set(null);
    try {
      await firstValueFrom(
        this.api.updateReminderPreferences({
          emailEnabled: this.emailEnabled(),
          pushEnabled: this.pushEnabled(),
          preferredLocalTime: this.preferredTime(),
          timezone: this.timezone(),
          daysOfWeek: this.selectedDays(),
          streakRiskEnabled: this.streakRiskEnabled(),
          srsDueEnabled: this.srsDueEnabled(),
          quietHoursStart: this.quietStart(),
          quietHoursEnd: this.quietEnd(),
        }),
      );
      this.feedbackTone.set('success');
      this.feedback.set('Налаштування нагадувань збережено.');
    } finally {
      this.saving.set(false);
    }
  }

  protected async sendTestEmail(): Promise<void> {
    this.sendingTest.set(true);
    this.feedback.set(null);
    this.lastUnsubscribePath.set(null);
    try {
      const res = await firstValueFrom(this.api.sendTestReminder());
      this.feedbackTone.set('success');
      this.feedback.set(`Тестовий лист із заголовками RFC 8058 надіслано на ${res.recipientEmail}.`);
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
      this.feedback.set('Не вдалося надіслати тестовий лист. Перевірте SMTP / Mailpit.');
    } finally {
      this.sendingTest.set(false);
    }
  }
}
