import { Component, computed, inject, linkedSignal, untracked } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { UiTabs, UiTabItem } from '../tabs/ui-tabs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TargetText } from '../target-text/target-text';
import { HandbookPrompts } from './handbook-prompts';

@Component({
  selector: 'll-handbook-practice',
  imports: [TranslatePipe, UiTabs, TargetText, HandbookPrompts],
  host: { class: 'contents' },
  templateUrl: './handbook-practice.html',
})
export class HandbookPractice extends HandbookPart {
  private readonly i18n = inject(I18nStore);
  protected readonly practiceTabs = computed<UiTabItem[]>(() => {
    const practice = this.handbook().practice;
    const tabs: UiTabItem[] = [];
    if (!practice) return tabs;
    if (practice.words.length) tabs.push({ id: 'reading', icon: '🔊',
      label: this.i18n.translate('lesson.tabReading'), badge: practice.words.length });
    if (practice.gaps.length) tabs.push({ id: 'gaps', icon: '🧩',
      label: this.i18n.translate('lesson.tabGaps'), badge: `${this.state().gapSolved.length}/${practice.gaps.length}` });
    if (practice.translations.length) tabs.push({ id: 'translations', icon: '🌐',
      label: this.i18n.translate('lesson.tabTranslations'), badge: `${this.state().translationSolved.length}/${practice.translations.length}` });
    return tabs;
  });

  protected readonly activePracticeTab = linkedSignal<string>(() => {
    const practice = this.handbook().practice;
    if (!practice) return 'reading';
    // Restore the saved tab once per lesson. Typing updates the resume anchor, not the current tab.
    const anchor = untracked(() => this.state().lastAnchorId);
    if (anchor?.startsWith('handbook-gap-') && practice.gaps.length) return 'gaps';
    if (anchor?.startsWith('handbook-translation-') && practice.translations.length) return 'translations';
    return practice.words.length ? 'reading' : practice.gaps.length ? 'gaps' : 'translations';
  });

  protected readonly hasPractice = computed(() => {
    const p = this.handbook().practice;
    return Boolean(p && (p.words.length > 0 || p.gaps.length > 0 || p.translations.length > 0));
  });
}
