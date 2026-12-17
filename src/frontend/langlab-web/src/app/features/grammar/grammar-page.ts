import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { GrammarApiService, GrammarTopicSummaryDto } from '../../core/learning/grammar-api.service';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { UiAlert, UiBadge, UiButton, UiIcon, UiSelect, UiSelectOption, UiStateBox } from '../../shared/ui';
import { UiInteractiveText } from '../../shared/ui/word-popover/ui-interactive-text';
import { UiSpeakButton } from '../../shared/ui/speak-button/ui-speak-button';

@Component({
  selector: 'll-grammar-page',
  imports: [
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiInteractiveText,
    UiSelect,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './grammar-page.html',
})
export class GrammarPage {
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);
  private readonly grammarApi = inject(GrammarApiService);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly levels = computed(() => ['ALL', ...new Set(this.dbTopics().map(topic => topic.levelCode))]);
  protected readonly categories = computed(() => ['ALL', ...new Set(this.dbTopics().map(topic => topic.category))]);

  private readonly context = computed(() => this.sessionStore.learningContext());
  protected readonly selectedLevel = linkedSignal({ source: this.context, computation: (): string => 'ALL' });
  protected readonly selectedCategory = linkedSignal({ source: this.context, computation: (): string => 'ALL' });
  protected readonly searchQuery = linkedSignal({ source: this.context, computation: (): string => '' });
  protected readonly startingPractice = signal(false);
  private readonly practiceError = linkedSignal({ source: this.context, computation: (): string | null => null });
  private readonly topics = rxResource({
    params: () => ({ language: this.context()?.language, generation: this.context()?.generation }),
    stream: ({ params }) => this.grammarApi.listGrammarTopics({ language: params.language }),
  });
  protected readonly loading = this.topics.isLoading;
  protected readonly dbTopics = computed(() => this.topics.hasValue()
    ? this.topics.value().filter(topic => !this.context()?.language || topic.targetLanguage === this.context()?.language) : []);
  protected readonly selectedSlug = linkedSignal<string | null>(() => this.filteredDbTopics()[0]?.slug ?? null);
  private readonly detail = rxResource({
    params: () => {
      const slug = this.selectedSlug();
      return slug ? { slug, language: this.context()?.language, generation: this.context()?.generation } : undefined;
    },
    stream: ({ params }) => this.grammarApi.getGrammarTopic(params.slug, params.language),
  });
  protected readonly loadingDetail = this.detail.isLoading;
  protected readonly activeDbTopic = computed(() => this.detail.hasValue() &&
    (!this.context()?.language || this.detail.value().targetLanguage === this.context()?.language) &&
    this.detail.value().slug === this.selectedSlug() ? this.detail.value() : null);
  protected readonly errorMessage = computed(() => this.practiceError() ?? (this.topics.error() || this.detail.error() ? 'common.errorGeneric' : null));

  protected readonly isEnglish = computed(() => this.i18n.locale() === 'en');
  protected readonly detailError = this.detail.error;
  protected readonly topicsError = this.topics.error;

  protected retry(): void {
    if (this.topics.error()) this.topics.reload();
    else this.detail.reload();
  }

  protected categoryLabel(category: string): string {
    const key = 'grammar.cat_' + category;
    const label = this.i18n.translate(key);
    return label === key ? category : label;
  }
  protected readonly categoryOptions = computed<readonly UiSelectOption[]>(() =>
    this.categories().map((cat) => ({
      value: cat,
      label:
        cat === 'ALL'
          ? this.i18n.translate('grammar.allCategories')
          : this.categoryLabel(cat),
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

  protected readonly canAskTutor = computed(() =>
    this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiTutor),
  );

  protected selectDbTopic(slug: string): void {
    this.practiceError.set(null);
    this.selectedSlug.set(slug);
  }

  protected async onStartTopicPractice(slug: string): Promise<void> {
    const owner = this.context();
    if (this.startingPractice() || this.activeDbTopic()?.slug !== slug) return;
    this.startingPractice.set(true);
    this.practiceError.set(null);
    try {
      const lang = this.activeDbTopic()?.targetLanguage ?? this.sessionStore.learningContext()?.language;
      const session = await firstValueFrom(this.grammarApi.startGrammarPractice(slug, lang));
      if (owner !== this.context() || slug !== this.selectedSlug()) return;
      await this.router.navigate(['/app/practice/session', session.sessionId]);
    } catch {
      if (owner === this.context() && slug === this.selectedSlug()) this.practiceError.set('practice.startError');
    } finally {
      this.startingPractice.set(false);
    }
  }
}
