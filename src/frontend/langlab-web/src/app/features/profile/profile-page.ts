import { validZone, zoneOptions } from '../../core/profile/timezone';
import { form, FormField, submit, validate } from '@angular/forms/signals';
import { rebaseDraft, toProfileDraft, toProfileRequest } from './profile-draft';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { Component, computed, effect, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { SessionProfile } from '../../core/session/session-profile';
import { ApiErrorKind, isApiError } from '../../core/api/api-error.model';
import { I18nStore, isUiLocale } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  UserProfileDto,
} from '../../core/profile/profile-api.service';
import { StudentProgressStore } from '../../core/progress/student-progress.store';
import { SessionStore } from '../../core/session/session.store';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { ThemeService } from '../../core/theme/theme.service';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiLink,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStatCard,
  UiStateBox,
  UiTabItem,
  UiTabs,
} from '../../shared/ui';
import { UserAvatar } from '../../shared/ui/shell';
import { ProfileBillingTab } from './components/profile-billing-tab';
import { ProfileNotificationsTab } from './components/profile-notifications-tab';
import { ProfilePrivacyTab } from './components/profile-privacy-tab';
import { ProfileSecurityTab } from './components/profile-security-tab';

const VALID_TABS = new Set(['account', 'learning', 'billing', 'notifications', 'security', 'privacy']);

@Component({
  selector: 'll-profile-page',
  imports: [
    FormField,
    NgOptimizedImage,
    ProfileBillingTab,
    ProfileNotificationsTab,
    ProfilePrivacyTab,
    ProfileSecurityTab,
    ThemeImagePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiLink,
    UiPageHeader,
    UiSelect,
    UiStatCard,
    UiStateBox,
    UiTabs,
    UserAvatar,
  ],
  templateUrl: './profile-page.html',
})
export class ProfilePage implements OnInit {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly route = inject(ActivatedRoute);
  private readonly profile = inject(SessionProfile);
  protected readonly sessionStore = inject(SessionStore);
  protected readonly progressStore = inject(StudentProgressStore);
  private readonly i18n = inject(I18nStore);
  private readonly themeService = inject(ThemeService);

  protected readonly cefrOptions = this.languageStore.levelOptions;
  protected readonly localeOptions = computed(() => this.languageStore.instructionLocales()
    .filter(isUiLocale)
    .map(value => ({ value, label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value })));
  protected readonly themeOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'System', label: this.i18n.translate('profile.themeSystem') },
    { value: 'Light', label: this.i18n.translate('profile.themeLight') },
    { value: 'Dark', label: this.i18n.translate('profile.themeDark') },
  ]);
  protected readonly dailyGoalPointsOptions = computed<readonly UiSelectOption[]>(() =>
    this.languageStore.dailyGoalPoints().map((pts) => ({
      value: String(pts),
      label: `${pts} ${this.i18n.translate('onboarding.pointsSuffix')}`,
    })),
  );

  protected readonly activeTab = signal<string>('account');
  protected readonly profileTabs = computed<readonly UiTabItem[]>(() => [
    { id: 'account', iconName: 'edit', label: this.i18n.translate('placeholder.tabAccount') },
    { id: 'learning', iconName: 'book-open', label: this.i18n.translate('placeholder.tabLearning') },
    { id: 'billing', iconName: 'credit-card', label: this.i18n.translate('profile.tabBilling') },
    { id: 'notifications', iconName: 'bell', label: this.i18n.translate('profile.tabNotifications') },
    { id: 'security', iconName: 'shield', label: this.i18n.translate('security.tabSecurity') },
    { id: 'privacy', iconName: 'lock', label: this.i18n.translate('privacy.tabPrivacy') },
  ]);

  protected readonly timezoneOptions = computed(() => zoneOptions(this.model().timezone));
  protected readonly conflict = signal(false);
  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly savedNotice = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly email = signal('');
  protected readonly version = signal(1);

  private readonly snapshot = signal(toProfileDraft());
  protected readonly model = signal(toProfileDraft());
  protected readonly fields = form(this.model, path => {
    validate(path.displayName, ({ value }) => value().trim() ? null : { kind: 'required' });
    validate(path.timezone, ({ value }) => validZone(value()) ? null : { kind: 'timezone' });
    validate(path.uiLocale, ({ value }) => isUiLocale(value()) ? null : { kind: 'locale' });
    validate(path.levelCode, ({ value }) => !value() || value() === this.snapshot().levelCode || this.languageStore.levels().includes(value())
      ? null : { kind: 'level' });
    validate(path.dailyGoalPoints, ({ value }) => value() === this.snapshot().dailyGoalPoints || this.languageStore.dailyGoalPoints().includes(Number(value()))
      ? null : { kind: 'points' });
  });
  protected readonly isDirty = computed(() => JSON.stringify(this.model()) !== JSON.stringify(this.snapshot()));
  protected readonly isFormInvalid = computed(() => !this.fields().valid() || this.conflict());

  constructor() {
    effect(() => {
      const saved = this.profile.savedLocale();
      if (!saved || this.loading() || this.version() + 1 !== saved.version) return;
      const previous = this.snapshot().uiLocale;
      this.version.set(saved.version);
      this.snapshot.update(model => ({ ...model, uiLocale: saved.locale }));
      this.model.update(model => model.uiLocale === previous ? { ...model, uiLocale: saved.locale } : model);
    });
  }

  async ngOnInit(): Promise<void> {
    const requestedTab = this.route.snapshot.queryParamMap.get('tab');
    if (requestedTab && VALID_TABS.has(requestedTab)) {
      this.activeTab.set(requestedTab);
    }

    void this.progressStore.loadRewards(this.sessionStore.user()?.activeTargetLanguage);
    try {
      const profile = await this.profile.read();
      if (profile) this.applyServerProfile(profile);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail);
        this.traceId.set(error.traceId);
      }
    } finally {
      this.loading.set(false);
    }
  }

  protected async reloadProfile(): Promise<void> {
    if (this.saving()) return;
    this.saving.set(true);
    try {
      const current = await this.profile.read();
      if (!current) return;
      const draft = rebaseDraft(this.snapshot(), this.model(), toProfileDraft(current));
      this.applyServerProfile(current);
      this.model.set(draft);
      this.errorMessage.set(null);
    } catch {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    } finally {
      this.saving.set(false);
    }
  }

  protected onCancel(): void {
    this.fields().reset({ ...this.snapshot() });
    if (this.conflict()) void this.reloadProfile();
    this.errorMessage.set(null);
    this.savedNotice.set(false);
  }

  protected async onSave(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.isDirty() || this.saving() || this.isFormInvalid()) {
      return;
    }

    await submit(this.fields, { action: () => this.persistProfile() });
  }

  private async persistProfile(): Promise<void> {
    this.saving.set(true);
    this.savedNotice.set(false);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const current = this.model();
      const updated = await this.profile.save(toProfileRequest(current, this.snapshot(), this.version()));
      if (!updated) return;
      const draft = rebaseDraft(current, this.model(), toProfileDraft(updated));
      this.applyServerProfile(updated);
      this.model.set(draft);
      this.themeService.setTheme(current.theme);

      this.savedNotice.set(true);
      void this.progressStore.loadRewards(updated.activeTargetLanguage);
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.traceId.set(error.traceId);
        this.conflict.set(error.kind === ApiErrorKind.Conflict);
        this.errorMessage.set(
          error.kind === ApiErrorKind.Conflict
            ? this.i18n.translate('forms.conflict')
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
    this.conflict.set(false);
    const next = toProfileDraft(profile);
    this.snapshot.set(next);
    this.fields().reset({ ...next });
  }
}
