import { validZone } from '../../core/profile/timezone';
import { OnboardingPlacement } from './onboarding-placement';
import { onboardingRequest, toggleChoice } from './onboarding-steps';
import { LanguageRegistryStore } from '../../core/languages/language-registry.store';
import { NgOptimizedImage } from '@angular/common';
import { linkedSignal, Component, computed, effect, inject, OnInit, signal } from '@angular/core';
import { Router } from '@angular/router';
import { isApiError } from '../../core/api/api-error.model';
import { DEFAULT_LOCALES } from '../../core/constants/app.constants';
import { I18nStore, UiLocale } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  OnboardingStepValue,
  UserProfileDto,
} from '../../core/profile/profile-api.service';
import { SessionProfile } from '../../core/session/session-profile';
import { ThemeImagePipe } from '../../core/theme/theme-image.pipe';
import { TargetLanguageSelector } from '../../shared/ui/shell';
import { TargetLangDirective } from '../../shared/ui/target-text/target-text';
import { UiAlert, UiBadge, UiButton, UiField, UiFieldControl, UiSelectionCard, UiStateBox } from '../../shared/ui';

const STEP_MAP: Readonly<Record<OnboardingStepValue, number>> = {
  NotStarted: 1,
  Goals: 2,
  Level: 3,
  Interests: 4,
  Plan: 4,
  Completed: 4,
};

@Component({
  selector: 'll-onboarding-page',
  imports: [
    NgOptimizedImage,
    ThemeImagePipe,
    TargetLangDirective,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiField,
    UiFieldControl,
    UiSelectionCard,
    UiStateBox,
    TargetLanguageSelector,
  ],
  templateUrl: './onboarding-page.html',
})
export class OnboardingPage implements OnInit {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly profile = inject(SessionProfile);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);

  protected readonly stepNumbers = [1, 2, 3, 4] as const;
  protected readonly cefrLevels = this.languageStore.levels;
  protected readonly allowedDailyGoalPoints = this.languageStore.dailyGoalPoints;

  protected readonly goalOptions = computed(() =>
    this.suggestions('goal', this.languageStore.goals(), { travel: '✈️', work: '💼', study: '🎓', relocation: '🏡', culture: '🎭' }));
  protected readonly interestOptions = computed(() =>
    this.suggestions('interest', this.languageStore.interests(), {
      food: '🥘', cinema: '🎬', tech: '💻', travel: '🗺️', 'daily-life': '☕', business: '📊',
    }));

  protected readonly levelDescription = this.i18n.levelDescription;

  private suggestions(kind: 'interest' | 'goal', codes: readonly string[], icons: Record<string, string>) {
    return codes.map(id => {
      const suffix = id.split('-').map(part => part.charAt(0).toUpperCase() + part.slice(1)).join('');
      const key = 'onboarding.' + kind + suffix;
      const label = this.i18n.translate(key);
      return { id, label: label === key ? id : label, icon: icons[id] ?? '✨' };
    });
  }

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly profileVersion = signal(1);
  protected readonly step = signal(1);
  protected readonly activeTargetLanguage = signal<string>(DEFAULT_LOCALES.defaultTarget);
  protected readonly selectedGoals = signal<readonly string[]>([]);
  protected readonly selectedLevel = linkedSignal<readonly string[], string>({
    source: this.cefrLevels,
    computation: (levels, previous) => previous?.value && levels.includes(previous.value) ? previous.value : levels[0] ?? '',
  });
  protected readonly selectedInterests = signal<readonly string[]>([]);
  protected readonly dailyGoalPoints = this.languageStore.dailyGoalPointsSelection();
  protected readonly uiLocale = signal<UiLocale>(DEFAULT_LOCALES.defaultUi);
  protected readonly timezone = signal<string>('UTC');

  protected readonly placement = new OnboardingPlacement(
    this.activeTargetLanguage, this.selectedGoals, this.cefrLevels, this.selectedLevel, this.errorMessage, this.traceId,
  );

  protected readonly timezoneValid = computed(() => validZone(this.timezone().trim()));
  protected readonly canContinue = computed(() =>
    !this.busy() && !this.placement.placementOpen() && (this.step() !== this.stepNumbers.length || this.timezoneValid()));
  private initialLocale: UiLocale = DEFAULT_LOCALES.defaultUi;

  constructor() {
    effect(() => {
      const saved = this.profile.savedLocale();
      if (!saved || this.loading() || this.profileVersion() + 1 !== saved.version) return;
      this.profileVersion.set(saved.version);
      if (this.uiLocale() === this.initialLocale) this.uiLocale.set(saved.locale);
      this.initialLocale = saved.locale;
    });
  }

  protected setTargetLanguage(code: string): void {
    if (this.busy() || code === this.activeTargetLanguage()) return;
    this.activeTargetLanguage.set(code);
    this.placement.reset();
    this.selectedLevel.set(this.cefrLevels()[0] ?? '');
    this.step.set(1);
    this.errorMessage.set(null);
    this.traceId.set(null);
  }

  async ngOnInit(): Promise<void> {
    try {
      const profile = await this.profile.read();
      if (!profile) return;
      this.hydrateFromProfile(profile);
      await this.placement.restore();
    } catch {
      this.timezone.set(Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC');
    } finally {
      this.loading.set(false);
    }
  }

  protected toggleGoal(goalId: string): void {
    this.selectedGoals.update(list => toggleChoice(list, goalId));
  }

  protected toggleInterest(interestId: string): void {
    this.selectedInterests.update(list => toggleChoice(list, interestId));
  }

  protected onLocaleSelect(event: Event): void {
    const next = (event.target as HTMLSelectElement).value === 'en' ? 'en' : 'uk';
    this.uiLocale.set(next);
  }

  protected onTimezoneInput(event: Event): void {
    this.timezone.set((event.target as HTMLInputElement).value);
  }

  protected onTimezoneKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.isComposing && !event.repeat) void this.saveAndContinue();
  }

  protected goBack(): void {
    if (this.busy()) return;
    this.placement.placementOpen.set(false);
    this.step.update((s) => Math.max(1, s - 1));
  }

  protected async skipOnboarding(): Promise<void> {
    if (this.busy()) return;
    await this.router.navigateByUrl('/app');
  }

  protected readonly busy = computed(() => this.saving() || this.placement.placementEvaluating() || this.placement.placementLoading());
  protected readonly locales = computed(() => this.languageStore.instructionLocales().map(value => ({
    value, name: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
  })));

  protected async saveAndContinue(): Promise<void> {
    if (!this.canContinue()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    const currentStep = this.step();
    const isFinal = currentStep === this.stepNumbers.length;

    try {
      const request = onboardingRequest(currentStep, {
        expectedVersion: this.profileVersion(), activeTargetLanguage: this.activeTargetLanguage(),
        goals: this.selectedGoals(), levelCode: this.selectedLevel(), interests: this.selectedInterests(),
        dailyGoalPoints: this.dailyGoalPoints(), uiLocale: this.uiLocale(), timezone: this.timezone().trim(),
      });
      const updated = await this.profile.save(request);
      if (!updated) return;
      this.profileVersion.set(updated.version);

      if (isFinal) {
        await this.router.navigateByUrl('/app');
      } else {
        this.placement.placementOpen.set(false);
        this.step.set(currentStep + 1);
      }
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
    } finally {
      this.saving.set(false);
    }
  }

  private hydrateFromProfile(profile: UserProfileDto): void {
    this.profileVersion.set(profile.version);
    this.activeTargetLanguage.set(profile.activeTargetLanguage);
    this.initialLocale = profile.uiLocale === 'en' ? 'en' : 'uk';
    this.uiLocale.set(this.initialLocale);
    this.timezone.set(profile.timezone || 'UTC');

    const lp = profile.activeLanguageProfile;
    this.selectedGoals.set(lp.goals);
    if (lp.levelCode) {
      this.selectedLevel.set(lp.levelCode);
    }
    this.selectedInterests.set(lp.interests);
    this.dailyGoalPoints.set(lp.dailyGoalPoints);
    this.step.set(STEP_MAP[lp.onboardingStep] ?? 1);
  }
}
