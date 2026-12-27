import { NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, untracked } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { UiIcon } from '../icon/ui-icon';
import { UiTabs, UiTabItem } from '../tabs/ui-tabs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TargetText } from '../target-text/target-text';
import { HandbookPrompts } from './handbook-prompts';
import type { HandbookPractice as HandbookPracticeData } from './handbook.models';

@Component({
  selector: 'll-handbook-practice',
  imports: [NgTemplateOutlet, TranslatePipe, UiIcon, UiTabs, TargetText, HandbookPrompts],
  host: { class: 'contents' },
  templateUrl: './handbook-practice.html',
})
export class HandbookPractice extends HandbookPart {
  private readonly i18n = inject(I18nStore);
  readonly practice = input.required<HandbookPracticeData>();
  readonly gapOffset = input(0);
  readonly translationOffset = input(0);
  readonly variant = input<'tabs' | 'stacked'>('tabs');
  readonly showAudio = input(true);
  readonly heading = input<string>('');

  protected readonly practiceTabs = computed<UiTabItem[]>(() => {
    const p = this.practice();
    const gStart = this.gapOffset();
    const tStart = this.translationOffset();
    const tabs: UiTabItem[] = [];
    if (p.words.length) {
      tabs.push({
        id: 'reading',
        iconName: 'volume',
        label: this.i18n.translate('lesson.tabReading'),
        badge: p.words.length,
      });
    }
    if (p.gaps.length) {
      const done = this.state().gapSolved.filter((i) => i >= gStart && i < gStart + p.gaps.length).length;
      tabs.push({
        id: 'gaps',
        iconName: 'puzzle',
        label: this.i18n.translate('lesson.tabGaps'),
        badge: `${done}/${p.gaps.length}`,
      });
    }
    if (p.translations.length) {
      const done = this.state().translationSolved.filter(
        (i) => i >= tStart && i < tStart + p.translations.length,
      ).length;
      tabs.push({
        id: 'translations',
        iconName: 'globe',
        label: this.i18n.translate('lesson.tabTranslations'),
        badge: `${done}/${p.translations.length}`,
      });
    }
    return tabs;
  });

  protected readonly activePracticeTab = linkedSignal<string>(() => {
    const p = this.practice();
    const anchor = untracked(() => this.state().lastAnchorId);
    if (anchor?.startsWith('handbook-gap-') && p.gaps.length) return 'gaps';
    if (anchor?.startsWith('handbook-translation-') && p.translations.length) return 'translations';
    return p.words.length ? 'reading' : p.gaps.length ? 'gaps' : 'translations';
  });

  protected readonly hasPractice = computed(() => {
    const p = this.practice();
    return Boolean(p.words.length > 0 || p.gaps.length > 0 || p.translations.length > 0);
  });
}
