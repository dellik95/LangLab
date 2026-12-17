import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { PracticeApiService } from '../../core/practice/practice-api.service';
import { ExerciseSessionDto, ExerciseSessionItemDto } from '../../core/practice/practice.models';
import { TargetLangDirective } from '../../shared/ui/target-text/target-text';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiLink, UiProgressRing, UiStateBox } from '../../shared/ui';

@Component({
  selector: 'll-practice-results-page',
  imports: [
    TargetLangDirective,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiLink,
    UiProgressRing,
    UiStateBox,
  ],
  templateUrl: './practice-results-page.html',
})
export class PracticeResultsPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly practiceApi = inject(PracticeApiService);

  protected readonly loading = signal(true);
  protected readonly retrying = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly session = signal<ExerciseSessionDto | null>(null);

  protected readonly correctItems = computed<readonly ExerciseSessionItemDto[]>(() =>
    (this.session()?.items ?? []).filter((i) => i.isAnswered && i.isCorrect),
  );

  protected readonly missedItems = computed<readonly ExerciseSessionItemDto[]>(() =>
    (this.session()?.items ?? []).filter((i) => !i.isAnswered || !i.isCorrect || i.score < 1),
  );

  async ngOnInit(): Promise<void> {
    const sessionId = this.route.snapshot.paramMap.get('id');
    if (!sessionId) {
      await this.router.navigate(['/app/practice']);
      return;
    }

    try {
      const loaded = await firstValueFrom(this.practiceApi.getSession(sessionId));
      this.session.set(loaded);
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.loading.set(false);
    }
  }

  protected async onRetryErrors(): Promise<void> {
    const s = this.session();
    if (!s || this.retrying() || this.missedItems().length === 0) {
      return;
    }

    this.retrying.set(true);
    this.errorMessage.set(null);
    try {
      const retrySession = await firstValueFrom(this.practiceApi.retryErrors(s.sessionId));
      await this.router.navigate(['/app/practice/session', retrySession.sessionId]);
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.retrying.set(false);
    }
  }
}
