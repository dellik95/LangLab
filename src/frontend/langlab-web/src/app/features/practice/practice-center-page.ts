import { DatePipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../core/practice/practice-api.service';
import { ExerciseTypeValue, PracticeModeSummaryDto } from '../../core/practice/practice.models';
import { SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiLink,
  UiPageHeader,
  UiProgressRing,
  UiStateBox,
} from '../../shared/ui';

@Component({
  selector: 'll-practice-center-page',
  imports: [
    DatePipe,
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
  protected readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly selectedLevel = signal<string | null>(null);
  protected readonly starting = signal(false);
  protected readonly startError = signal<string | null>(null);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly overviewResource = resource({
    params: () => this.activeLanguage(),
    loader: ({ params }) => firstValueFrom(this.practiceApi.getOverview(params)),
  });

  protected readonly overview = computed(() => this.overviewResource.value() ?? null);
  protected readonly skillModes = computed<readonly PracticeModeSummaryDto[]>(() =>
    (this.overview()?.modes ?? []).filter((m) => m.exerciseType !== null),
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

  protected modeIcon(modeKey: string): string {
    switch (modeKey) {
      case 'multiplechoice':
        return '☑️';
      case 'fillinblank':
        return '✍️';
      case 'truefalse':
        return '⚖️';
      case 'wordorder':
        return '🧩';
      case 'matching':
        return '🔗';
      case 'translation':
        return '🌐';
      case 'conjugation':
        return '📐';
      case 'dictation':
        return '🎧';
      case 'readingcomprehension':
        return '📖';
      case 'errorcorrection':
        return '🔍';
      case 'freewriting':
        return '📝';
      case 'roleplayprompt':
        return '🎭';
      case 'spokenresponse':
        return '🎙️';
      default:
        return '🎯';
    }
  }

  protected modeBgClass(modeKey: string): string {
    switch (modeKey) {
      case 'multiplechoice':
      case 'freewriting':
        return 'bg-[var(--color-primary-soft)]';
      case 'fillinblank':
      case 'conjugation':
        return 'bg-[var(--color-accent-warm-soft)]';
      case 'truefalse':
      case 'dictation':
        return 'bg-[var(--color-pastel-sky)]';
      case 'wordorder':
      case 'readingcomprehension':
      case 'roleplayprompt':
        return 'bg-[var(--color-pastel-lavender)]';
      case 'matching':
      case 'spokenresponse':
        return 'bg-[var(--color-success-soft)]';
      default:
        return 'bg-[var(--color-rose-soft)]';
    }
  }
}
