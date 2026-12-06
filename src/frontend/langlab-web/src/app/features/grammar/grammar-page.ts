import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { ENTITLEMENT_KEYS, SessionStore } from '../../core/session/session.store';
import { UiBadge, UiHint, UiIcon, UiSpeakButton } from '../../shared/ui';
import { GrammarTopic, SPANISH_GRAMMAR_TOPICS } from './grammar-topics.data';

@Component({
  selector: 'll-grammar-page',
  imports: [RouterLink, TranslatePipe, UiBadge, UiHint, UiIcon, UiSpeakButton],
  templateUrl: './grammar-page.html',
})
export class GrammarPage {
  private readonly i18n = inject(I18nStore);
  protected readonly sessionStore = inject(SessionStore);

  protected readonly topics: readonly GrammarTopic[] = SPANISH_GRAMMAR_TOPICS;
  protected readonly selectedTopicId = signal<string>(SPANISH_GRAMMAR_TOPICS[0].id);

  protected readonly isEnglish = computed(() => this.i18n.locale() === 'en');

  protected readonly activeTopic = computed<GrammarTopic>(
    () => this.topics.find((t) => t.id === this.selectedTopicId()) ?? this.topics[0],
  );

  protected readonly canAskTutor = computed(() =>
    this.sessionStore.hasEntitlement(ENTITLEMENT_KEYS.aiTutor),
  );

  protected selectTopic(id: string): void {
    this.selectedTopicId.set(id);
  }
}
