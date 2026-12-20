import { Component, signal } from '@angular/core';
import { HandbookPart } from './handbook-part';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiIcon, UiIconName } from '../icon/ui-icon';
import { UiInteractiveText } from '../word-popover/ui-interactive-text';
import type { HandbookTable } from './handbook.models';
import { HandbookAlphabet } from './handbook-alphabet';
import { HandbookExamples } from './handbook-examples';
import { UiRichText } from '../rich-text/ui-rich-text';

@Component({
  selector: 'll-handbook-theory',
  imports: [TranslatePipe, UiIcon, UiInteractiveText, UiRichText, HandbookAlphabet, HandbookExamples],
  host: { class: 'contents' },
  templateUrl: './handbook-theory.html',
})
export class HandbookTheory extends HandbookPart {
  private readonly sectionCollapseOverrides = signal<ReadonlyMap<string, boolean>>(new Map());
  protected calloutIcon(tone: string): UiIconName {
    switch (tone) {
      case 'culture':
        return 'globe';
      case 'warning':
        return 'alert-triangle';
      case 'grammar':
        return 'book-open';
      default:
        return 'lightbulb';
    }
  }

  protected calloutClasses(tone: string): string {
    switch (tone) {
      case 'culture':
        return 'border-[var(--color-info)]/30 bg-[var(--color-pastel-sky,var(--color-primary-soft))]/55 text-[var(--color-text-primary)]';
      case 'warning':
        return 'border-[var(--color-warning)]/40 bg-[var(--color-warning-soft)]/50 text-[var(--color-text-primary)]';
      case 'grammar':
        return 'border-[var(--color-primary)]/30 bg-[var(--color-pastel-lavender)] text-[var(--color-text-primary)]';
      default:
        return 'border-[var(--color-success)]/35 bg-[var(--color-success-soft)]/45 text-[var(--color-text-primary)]';
    }
  }

  protected speakerInitials(speaker: string): string {
    const clean = (speaker || '?').trim();
    return clean.slice(0, 2).toUpperCase();
  }

  protected isSectionCollapsed(sectionId: string): boolean {
    return this.sectionCollapseOverrides().get(sectionId) ?? this.isSectionCompleted(sectionId);
  }

  protected toggleSectionCollapsed(sectionId: string): void {
    const collapsed = !this.isSectionCollapsed(sectionId);
    this.sectionCollapseOverrides.update((overrides) => new Map(overrides).set(sectionId, collapsed));
  }

  protected isSectionCompleted(sectionId: string): boolean {
    return this.state().completedSections.includes(sectionId);
  }

  protected toggleSectionCompleted(sectionId: string): void {
    this.updateState(
      (prev) => {
        const exists = prev.completedSections.includes(sectionId);
        const completedSections = exists
          ? prev.completedSections.filter((id) => id !== sectionId)
          : [...prev.completedSections, sectionId];
        return { ...prev, completedSections };
      },
      `handbook-${sectionId}`,
    );
  }

  protected readingText(cell: string, table: HandbookTable, column: number): string {
    if (table.readingColumns != null) {
      if (!table.readingColumns.includes(column)) return '';
    } else {
      // Older imports omitted the author's reading columns.
      const header = table.headers[column]?.trim() ?? '';
      if (/^(Використання|Вимова|Голосна|День|Звук|Знак|Значення|Комбінація|Літери|Наголос|Особа|Переклад|Правило|Практика|Символ|Ситуація|Тема|Тип|Українська|Хто говорить|Category|Combination|Day|English|Function|Letter|Letters|Meaning|Note|Notes|Person|Practice|Pronunciation|Rule|Sign|Situation|Sound|Speaker|Stress|Symbol|Topic|Translation|Type|Ukrainian|Usage|Vowel)$/iu.test(header)) return '';
    }
    const term = cell.split(/\s+[—–-]\s+(?=[^—–]*\p{Script=Cyrillic})/u, 1)[0].trim();
    if (!term || /^\[.*\]$|^\/.*\/$/u.test(term)) return '';
    return this.wordContextMenu.isTargetLanguageText(term, this.targetLanguage()) ? term : '';
  }
}
