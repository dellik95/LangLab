import { rxResource } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { DEFAULT_LOCALES } from '../../core/constants/app.constants';
import { PluralPipe } from '../../core/i18n/plural.pipe';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../core/practice/practice-api.service';
import { ExerciseTypeValue, PracticeModeSummaryDto } from '../../core/practice/practice.models';
import { ENTITLEMENT_KEYS, type EntitlementKey, SessionStore } from '../../core/session/session.store';

const AI_PRACTICE_MODE_ENTITLEMENTS: Readonly<Record<string, EntitlementKey>> = {
  freewriting: ENTITLEMENT_KEYS.aiWritingReview,
  roleplayprompt: ENTITLEMENT_KEYS.aiRoleplay,
  spokenresponse: ENTITLEMENT_KEYS.aiPronunciation,
};
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiIconName,
  UiLink,
  UiPageHeader,
  UiProgressRing,
  UiStateBox,
} from '../../shared/ui';

@Component({
  selector: 'll-practice-center-page',
  imports: [
    DatePipe,
    PluralPipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiLink,
    UiPageHeader,
    UiProgressRing,
    UiStateBox,
  ],
  templateUrl: './practice-center-page.html',
})
export class PracticeCenterPage {
  private readonly practiceApi = inject(PracticeApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly selectedLevel = signal<string | null>(null);
  protected readonly starting = signal(false);
  protected readonly startError = signal<string | null>(null);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? DEFAULT_LOCALES.defaultTarget,
  );

  protected readonly overviewResource = rxResource({
    params: () => this.activeLanguage(),
    stream: ({ params }) => this.practiceApi.getOverview(params),
  });

  protected readonly overview = computed(() => this.overviewResource.hasValue() ? this.overviewResource.value() : null);
  protected readonly levelFilters = computed(() => [
    null, ...new Set((this.overview()?.modes ?? []).flatMap(mode => mode.levels)),
  ]);
  protected readonly skillModes = computed<readonly PracticeModeSummaryDto[]>(() =>
    (this.overview()?.modes ?? []).filter((m) => {
      if (m.exerciseType === null) return false;
      const requiredEntitlement = AI_PRACTICE_MODE_ENTITLEMENTS[m.modeKey];
      return !requiredEntitlement || this.sessionStore.hasEntitlement(requiredEntitlement);
    }),
  );

  protected async startPractice(
    exerciseType: ExerciseTypeValue | null = null,
    modeKey = 'mixed',
  ): Promise<void> {
    if (this.starting()) {
      return;
    }

    this.starting.set(true);
    this.startError.set(null);
    try {
      const session = await firstValueFrom(
        this.practiceApi.startSession({
          exerciseType,
          mode: modeKey,
          levelCode: this.selectedLevel(),
          count: 6,
        }),
      );
      await this.router.navigate(['/app/practice/session', session.sessionId]);
    } catch {
      this.startError.set('practice.startError');
    } finally {
      this.starting.set(false);
    }
  }

  protected modeIconName(modeKey: string): UiIconName {
    const normalized = modeKey.startsWith('grammar:') ? 'grammar' : modeKey;
    switch (normalized) {
      case 'multiplechoice':
        return 'check-circle';
      case 'fillinblank':
        return 'edit';
      case 'truefalse':
        return 'sliders';
      case 'wordorder':
        return 'layers';
      case 'matching':
        return 'swap';
      case 'translation':
        return 'globe';
      case 'conjugation':
        return 'book-open';
      case 'dictation':
        return 'activity';
      case 'readingcomprehension':
        return 'book';
      case 'errorcorrection':
        return 'search';
      case 'freewriting':
        return 'file-text';
      case 'roleplayprompt':
        return 'message';
      case 'spokenresponse':
        return 'sparkles';
      case 'grammar':
        return 'book-open';
      case 'mistakes':
      case 'micro_mistakes':
        return 'refresh';
      default:
        return 'target';
    }
  }

  protected formatSessionMode(modeKey: string): string {
    const translationKey = `practice.mode_${modeKey}`;
    const translated = this.i18n.translate(translationKey);
    if (translated !== translationKey) {
      return translated;
    }
    if (modeKey.startsWith('grammar:')) {
      const topic = modeKey.slice('grammar:'.length).replace(/[-_]+/g, ' ').trim();
      return topic ? `${this.i18n.translate('nav.grammar')} · ${topic}` : this.i18n.translate('nav.grammar');
    }
    return modeKey.replace(/[:_-]+/g, ' ').trim();
  }

  protected modeBgClass(modeKey: string): string {
    switch (modeKey) {
      case 'multiplechoice':
      case 'freewriting':
        return 'bg-[var(--color-primary-soft)] text-[var(--color-primary-on-soft)]';
      case 'fillinblank':
      case 'conjugation':
        return 'bg-[var(--color-accent-warm-soft)] text-[var(--color-accent-warm-ink)]';
      case 'truefalse':
      case 'dictation':
        return 'bg-[var(--color-pastel-sky)] text-[#0369A1] dark:text-[#7DD3FC]';
      case 'wordorder':
      case 'readingcomprehension':
      case 'roleplayprompt':
        return 'bg-[var(--color-pastel-lavender)] text-[var(--color-primary-on-soft)]';
      case 'matching':
      case 'spokenresponse':
        return 'bg-[var(--color-success-soft)] text-[var(--color-success-ink)]';
      default:
        return 'bg-[var(--color-rose-soft)] text-[var(--color-primary-on-soft)]';
    }
  }
}
