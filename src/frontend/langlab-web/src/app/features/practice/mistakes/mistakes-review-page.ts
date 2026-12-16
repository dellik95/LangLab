import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { MistakesApiService } from '../../../core/practice/mistakes-api.service';
import { SessionStore } from '../../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiLink,
  UiPageHeader,
  UiProgressBar,
  UiStatCard,
  UiStateBox,
} from '../../../shared/ui';

@Component({
  selector: 'll-mistakes-review-page',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiLink,
    UiPageHeader,
    UiProgressBar,
    UiStatCard,
    UiStateBox,
  ],
  templateUrl: './mistakes-review-page.html',
})
export class MistakesReviewPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly mistakesApi = inject(MistakesApiService);
  private readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly starting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly activeLanguage = computed(
    () => this.sessionStore.user()?.activeTargetLanguage ?? 'es',
  );

  protected readonly queueResource = resource({
    params: () => this.activeLanguage(),
    loader: ({ params }) => firstValueFrom(this.mistakesApi.getMistakes(params, 30)),
  });

  protected readonly queue = computed(() => this.queueResource.value() ?? null);

  protected async startMicroSession(): Promise<void> {
    if (this.starting()) return;
    this.starting.set(true);
    this.errorMessage.set(null);
    try {
      const session = await firstValueFrom(
        this.mistakesApi.startMicroSession(this.activeLanguage(), 8),
      );
      await this.router.navigate(['/app/practice/session', session.sessionId]);
    } catch {
      this.errorMessage.set('ux.mistakesStartError');
    } finally {
      this.starting.set(false);
    }
  }
}
