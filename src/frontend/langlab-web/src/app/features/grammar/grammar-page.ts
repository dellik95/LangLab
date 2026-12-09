import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import {
  GrammarTopicDetailDto,
  GrammarTopicSummaryDto,
  Wave5LearningApiService,
} from '../../core/learning/wave5-learning-api.service';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiHint,
  UiIcon,
  UiInteractiveText,
  UiSelect,
  UiSelectOption,
  UiSpeakButton,
  UiStateBox,
} from '../../shared/ui';
import { GrammarTopic, SPANISH_GRAMMAR_TOPICS } from './grammar-topics.data';

@Component({
  selector: 'll-grammar-page',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiHint,
    UiIcon,
    UiInteractiveText,
    UiSelect,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './grammar-page.html',
})
export class GrammarPage implements OnInit {
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);
  private readonly learningApi = inject(Wave5LearningApiService, { optional: true });
  protected readonly sessionStore = inject(SessionStore);

  protected readonly levels = ['ALL', 'A1', 'A2', 'B1'] as const;
  protected readonly categories = ['ALL', 'verbs', 'tenses', 'articles', 'pronouns', 'prepositions'] as const;

  protected readonly selectedLevel = signal<string>('ALL');
  protected readonly selectedCategory = signal<string>('ALL');
  protected readonly searchQuery = signal<string>('');
  protected readonly loading = signal(false);
  protected readonly loadingDetail = signal(false);
  protected readonly startingPractice = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly dbTopics = signal<readonly GrammarTopicSummaryDto[]>([]);
  protected readonly activeDbTopic = signal<GrammarTopicDetailDto | null>(null);
  protected readonly selectedSlug = signal<string | null>(null);

  // Fallback for isolated unit tests without HttpClient
  protected readonly fallbackTopics: readonly GrammarTopic[] = SPANISH_GRAMMAR_TOPICS;
  protected readonly selectedFallbackId = signal<string>(SPANISH_GRAMMAR_TOPICS[0].id);

  protected readonly isEnglish = computed(() => this.i18n.locale() === 'en');
  protected readonly useApiMode = computed(() => this.dbTopics().length > 0);
  protected readonly categoryOptions = computed<readonly UiSelectOption[]>(() =>
    this.categories.map((cat) => ({
      value: cat,
      label:
        cat === 'ALL'
          ? this.i18n.translate('grammar.allCategories')
          : this.i18n.translate(`grammar.cat_${cat}`),
    })),
  );

  protected readonly filteredDbTopics = computed<readonly GrammarTopicSummaryDto[]>(() => {
    const lvl = this.selectedLevel();
    const cat = this.selectedCategory();
    const q = this.searchQuery().trim().toLowerCase();
    return this.dbTopics().filter((t) => {
      if (lvl !== 'ALL' && t.levelCode !== lvl) return false;
      if (cat !== 'ALL' && t.category !== cat) return false;
      if (
        q &&
        !t.titleUk.toLowerCase().includes(q) &&
        !t.titleEn.toLowerCase().includes(q) &&
        !t.summaryUk.toLowerCase().includes(q) &&
        !t.summaryEn.toLowerCase().includes(q)
      ) {
        return false;
      }
      return true;
    });
  });

  protected readonly activeFallbackTopic = computed<GrammarTopic>(
    () => this.fallbackTopics.find((t) => t.id === this.selectedFallbackId()) ?? this.fallbackTopics[0],
  );

  protected readonly canAskTutor = computed(() =>
    this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiTutor),
  );

  ngOnInit(): void {
    if (this.learningApi) {
      void this.loadTopics();
    }
  }

  protected async loadTopics(): Promise<void> {
    if (!this.learningApi) return;
    this.loading.set(true);
    this.errorMessage.set(null);
    try {
      const lang = this.sessionStore.user()?.activeTargetLanguage ?? 'es';
      const list = await firstValueFrom(this.learningApi.listGrammarTopics({ language: lang }));
      this.dbTopics.set(list);
      if (list.length > 0) {
        await this.selectDbTopic(list[0].slug);
      }
    } catch {
      // Keep fallback topics visible if offline
    } finally {
      this.loading.set(false);
    }
  }

  protected async selectDbTopic(slug: string): Promise<void> {
    if (!this.learningApi) return;
    this.selectedSlug.set(slug);
    this.loadingDetail.set(true);
    this.errorMessage.set(null);
    try {
      const lang = this.sessionStore.user()?.activeTargetLanguage ?? 'es';
      const detail = await firstValueFrom(this.learningApi.getGrammarTopic(slug, lang));
      this.activeDbTopic.set(detail);
    } catch {
      this.errorMessage.set('common.errorGeneric');
    } finally {
      this.loadingDetail.set(false);
    }
  }

  protected async onStartTopicPractice(slug: string): Promise<void> {
    if (!this.learningApi || this.startingPractice()) return;
    this.startingPractice.set(true);
    this.errorMessage.set(null);
    try {
      const lang = this.sessionStore.user()?.activeTargetLanguage ?? 'es';
      const session = await firstValueFrom(this.learningApi.startGrammarPractice(slug, lang));
      await this.router.navigate(['/app/practice/session', session.sessionId]);
    } catch {
      this.errorMessage.set('practice.startError');
    } finally {
      this.startingPractice.set(false);
    }
  }

  protected selectFallbackTopic(id: string): void {
    this.selectedFallbackId.set(id);
  }
}
