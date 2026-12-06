import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { form, FormField, required } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { ApiErrorKind, isApiError } from '../../core/api/api-error.model';
import { I18nStore, UiLocale } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  ProfileApiService,
  UiThemeValue,
  UserProfileDto,
} from '../../core/profile/profile-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { ThemeService } from '../../core/theme/theme.service';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiLink,
  UiPageHeader,
  UiStatCard,
  UiStateBox,
  UiTabItem,
  UiTabs,
  UserAvatar,
} from '../../shared/ui';
import { ProfilePrivacyTab } from './components/profile-privacy-tab';
import { ProfileSecurityTab } from './components/profile-security-tab';

interface ProfileFormModel {
  readonly displayName: string;
  readonly uiLocale: UiLocale;
  readonly theme: UiThemeValue;
  readonly timezone: string;
  readonly levelCode: string;
  readonly dailyMinutes: number;
}

interface TimezoneOption {
  readonly value: string;
  readonly label: string;
}

const COMMON_TIMEZONES: readonly TimezoneOption[] = [
  { value: 'Europe/Kyiv', label: '(UTC+02:00) Europe/Kyiv' },
  { value: 'Europe/Madrid', label: '(UTC+01:00) Europe/Madrid' },
  { value: 'Europe/Warsaw', label: '(UTC+01:00) Europe/Warsaw' },
  { value: 'Europe/Berlin', label: '(UTC+01:00) Europe/Berlin' },
  { value: 'Europe/Paris', label: '(UTC+01:00) Europe/Paris' },
  { value: 'Europe/Rome', label: '(UTC+01:00) Europe/Rome' },
  { value: 'Europe/Prague', label: '(UTC+01:00) Europe/Prague' },
  { value: 'Europe/Vienna', label: '(UTC+01:00) Europe/Vienna' },
  { value: 'Europe/London', label: '(UTC+00:00) Europe/London' },
  { value: 'Europe/Lisbon', label: '(UTC+00:00) Europe/Lisbon' },
  { value: 'UTC', label: '(UTC+00:00) UTC' },
  { value: 'Europe/Athens', label: '(UTC+02:00) Europe/Athens' },
  { value: 'Europe/Bucharest', label: '(UTC+02:00) Europe/Bucharest' },
  { value: 'America/New_York', label: '(UTC-05:00) America/New_York' },
  { value: 'America/Toronto', label: '(UTC-05:00) America/Toronto' },
  { value: 'America/Chicago', label: '(UTC-06:00) America/Chicago' },
  { value: 'America/Mexico_City', label: '(UTC-06:00) America/Mexico_City' },
  { value: 'America/Los_Angeles', label: '(UTC-08:00) America/Los_Angeles' },
  { value: 'America/Bogota', label: '(UTC-05:00) America/Bogota' },
  { value: 'America/Argentina/Buenos_Aires', label: '(UTC-03:00) America/Buenos_Aires' },
  { value: 'Asia/Tokyo', label: '(UTC+09:00) Asia/Tokyo' },
];

@Component({
  selector: 'll-profile-page',
  imports: [
    FormField,
    NgOptimizedImage,
    ProfilePrivacyTab,
    ProfileSecurityTab,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiLink,
    UiPageHeader,
    UiStatCard,
    UiStateBox,
    UiTabs,
    UserAvatar,
  ],
  templateUrl: './profile-page.html',
})
export class ProfilePage implements OnInit {
  private readonly profileApi = inject(ProfileApiService);
  protected readonly sessionStore = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  private readonly i18n = inject(I18nStore);
  private readonly themeService = inject(ThemeService);

  protected readonly cefrLevels = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'] as const;
  protected readonly allowedDailyMinutes = [5, 10, 15, 20, 30] as const;
  protected readonly activeTab = signal<string>('account');
  protected readonly profileTabs = computed<readonly UiTabItem[]>(() => [
    { id: 'account', iconName: 'edit', label: this.i18n.translate('placeholder.tabAccount') },
    { id: 'learning', iconName: 'book-open', label: this.i18n.translate('placeholder.tabLearning') },
    { id: 'security', iconName: 'shield', label: this.i18n.translate('security.tabSecurity') },
    { id: 'privacy', iconName: 'shield', label: this.i18n.translate('privacy.tabPrivacy') },
  ]);
  protected readonly timezoneOptions = computed<readonly TimezoneOption[]>(() => {
    const currentTz = this.model().timezone?.trim();
    if (!currentTz || COMMON_TIMEZONES.some((t) => t.value === currentTz)) {
      return COMMON_TIMEZONES;
    }
    return [{ value: currentTz, label: currentTz }, ...COMMON_TIMEZONES];
  });

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly savedNotice = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly email = signal('');
  protected readonly version = signal(1);

  private readonly snapshot = signal<ProfileFormModel>({
    displayName: '',
    uiLocale: 'uk',
    theme: 'System',
    timezone: 'UTC',
    levelCode: 'A1',
    dailyMinutes: 15,
  });

  protected readonly model = signal<ProfileFormModel>({ ...this.snapshot() });
  protected readonly profileForm = form(this.model, (path) => {
    required(path.displayName);
  });

  protected readonly isDirty = computed(
    () => JSON.stringify(this.model()) !== JSON.stringify(this.snapshot()),
  );

  async ngOnInit(): Promise<void> {
    void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
    try {
      const profile = await firstValueFrom(this.profileApi.getProfile());
      this.applyServerProfile(profile);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail);
        this.traceId.set(error.traceId);
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected onDailyMinutesChange(event: Event): void {
    const minutes = Number.parseInt((event.target as HTMLSelectElement).value, 10);
    if (Number.isFinite(minutes)) {
      this.model.update((m) => ({ ...m, dailyMinutes: minutes }));
    }
  }

  protected onCancel(): void {
    this.model.set({ ...this.snapshot() });
    this.errorMessage.set(null);
    this.savedNotice.set(false);
  }

  protected async onSave(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.isDirty() || this.saving() || this.profileForm().invalid()) {
      return;
    }

    this.saving.set(true);
    this.savedNotice.set(false);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const current = this.model();
      const updated = await firstValueFrom(
        this.profileApi.patchProfile({
          expectedVersion: this.version(),
          displayName: current.displayName.trim(),
          uiLocale: current.uiLocale,
          theme: current.theme,
          timezone: current.timezone.trim(),
          levelCode: current.levelCode,
          dailyMinutes: current.dailyMinutes,
        }),
      );

      this.applyServerProfile(updated);
      this.i18n.setLocale(current.uiLocale);
      this.themeService.setTheme(current.theme);

      const user = this.sessionStore.user();
      if (user) {
        this.sessionStore.updateUser({
          ...user,
          displayName: updated.displayName,
          uiLocale: updated.uiLocale,
        });
      }

      this.savedNotice.set(true);
      void this.progressStore.loadRewards(updated.activeTargetLanguage);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.traceId.set(error.traceId);
        this.errorMessage.set(
          error.kind === ApiErrorKind.Conflict
            ? this.i18n.translate('common.errorConflict')
            : error.detail || this.i18n.translate('common.errorGeneric'),
        );
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }

  private applyServerProfile(profile: UserProfileDto): void {
    this.email.set(profile.email);
    this.version.set(profile.version);
    const next: ProfileFormModel = {
      displayName: profile.displayName,
      uiLocale: profile.uiLocale === 'en' ? 'en' : 'uk',
      theme: profile.theme,
      timezone: profile.timezone || 'UTC',
      levelCode: profile.activeLanguageProfile.levelCode ?? 'A1',
      dailyMinutes: profile.activeLanguageProfile.dailyMinutes,
    };
    this.snapshot.set(next);
    this.model.set({ ...next });
  }
}
