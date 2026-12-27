import { rxResource } from '@angular/core/rxjs-interop';
import { AiQuota } from '../components/ai-quota';
import { AiUnavailableBanner } from '../components/ai-unavailable-banner';
import { isAiAgentUnavailable } from '../../../core/ai/ai-quota.helpers';
import { AiUsageApi } from '../../../core/ai/ai-usage-api.service';
import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { Component, computed, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { WritingApi } from '../../../core/ai/writing-api.service';
import {
  WritingAnnotationCategory,
  WritingAnnotationDto,
  WritingReviewDto,
  WritingReviewSummaryDto,
} from '../../../core/ai/ai.models';
import { aiErrors } from '../ai-error';
import { aiContext, aiHistory } from '../ai-tool';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { UiAlert, UiBadge, UiButton, UiIcon, UiStateBox } from '../../../shared/ui';
import { UiSpeakButton } from '../../../shared/ui/speak-button/ui-speak-button';
import { AiToolsNav } from '../components/ai-tools-nav';


export interface HighlightSegment {
  readonly id: string;
  readonly text: string;
  readonly annotationIndex: number | null;
  readonly annotation: WritingAnnotationDto | null;
}

@Component({
  selector: 'll-ai-writing-page',
  imports: [
    AiQuota,
    AiUnavailableBanner,
    AiToolsNav,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiIcon,
    UiSpeakButton,
    UiStateBox,
  ],
  templateUrl: './ai-writing-page.html',
})
export class AiWritingPage {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly usage = inject(AiUsageApi);
  private readonly aiApi = inject(WritingApi);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );
  protected readonly direction = computed(() => this.languageStore.findByCode(this.language()).writingDirection);
  private readonly context = aiContext(this.language);

  protected readonly writingTypes = this.languageStore.writingTypes;
  protected readonly levels = this.languageStore.levels;
  protected readonly specialChars = computed(() => this.languageStore.findByCode(
    this.language(),
  ).specialChars);

  protected readonly selectedType = optionSelection(this.writingTypes);
  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly sourceText = this.context.local('');
  protected readonly sourceVersion = this.context.local(1);

  protected readonly currentReview = this.context.local<WritingReviewDto | null>(null);
  private readonly history = aiHistory(this.context, () => this.aiApi.listWritingReviews());
  protected readonly recentReviews = this.history.items;
  protected readonly selectedAnnotationIndex = this.context.local<number | null>(null);
  private readonly quotaSource = rxResource({
    params: this.context.key,
    stream: () => this.usage.getQuota('writing-coach'),
  });
  protected readonly quota = computed(() => this.quotaSource.hasValue() ? this.quotaSource.value() : null);
  protected readonly aiUnavailable = computed(() => isAiAgentUnavailable(this.quota()));

  protected readonly reviewing = this.context.local(false);
  protected readonly loadingHistory = this.history.loading;
  protected readonly copied = this.context.local(false);
  protected readonly errors = aiErrors(this.context.key, () => this.history.error());

  protected readonly sampleTexts: readonly { readonly id: string; readonly labelKey: string; readonly text: string }[] = [
    {
      id: 'restaurant',
      labelKey: 'ai.writingSamplePast',
      text: 'Ayer voy al restaurante con mis amigos y tomo un cafe muy bueno.',
    },
    {
      id: 'madrid',
      labelKey: 'ai.writingSampleTrip',
      text: 'Hola Maria, soy en Madrid hoy. La ciudad es muy bonita y quiero visitar el museo del Prado.',
    },
  ];

  /**
   * True when the learner edited the text after receiving a review (#89: mark old review as previous
   * and never overlay stale ranges on edited text).
   */
  protected readonly isReviewOutdated = computed(() => {
    const review = this.currentReview();
    if (!review) return false;
    return review.sourceText.trim() !== this.sourceText().trim();
  });

  protected readonly annotatedSegments = computed<readonly HighlightSegment[]>(() => {
    const review = this.currentReview();
    if (!review) return [];
    const text = review.sourceText;
    const validAnnotations = review.annotations
      .filter((a) => a.start >= 0 && a.length > 0 && a.start + a.length <= text.length)
      .sort((a, b) => a.start - b.start);

    const segments: HighlightSegment[] = [];
    let cursor = 0;

    validAnnotations.forEach((ann, index) => {
      if (ann.start < cursor) {
        return;
      }
      if (ann.start > cursor) {
        segments.push({
          id: `plain-${cursor}`,
          text: text.slice(cursor, ann.start),
          annotationIndex: null,
          annotation: null,
        });
      }
      segments.push({
        id: `ann-${index}-${ann.start}`,
        text: text.slice(ann.start, ann.start + ann.length),
        annotationIndex: index,
        annotation: ann,
      });
      cursor = ann.start + ann.length;
    });

    if (cursor < text.length) {
      segments.push({
        id: `plain-tail-${cursor}`,
        text: text.slice(cursor),
        annotationIndex: null,
        annotation: null,
      });
    }

    return segments;
  });

  protected readonly wordCount = computed(() => {
    const trimmed = this.sourceText().trim();
    return trimmed ? trimmed.split(/\s+/).length : 0;
  });



  protected onTextInput(event: Event): void {
    const next = (event.target as HTMLTextAreaElement).value;
    this.sourceText.set(next);
    if (this.currentReview() && this.currentReview()!.sourceText.trim() !== next.trim()) {
      this.sourceVersion.set(this.currentReview()!.sourceVersion + 1);
    }
  }

  protected appendSpecialChar(ch: string): void {
    this.sourceText.update((v) => v + ch);
  }

  protected applySample(text: string): void {
    this.sourceText.set(text);
    this.sourceVersion.set((this.currentReview()?.sourceVersion ?? 0) + 1);
  }

  protected onSelectAnnotation(index: number): void {
    this.selectedAnnotationIndex.set(index);
  }

  protected categoryHighlightClass(category: WritingAnnotationCategory, isSelected: boolean): string {
    const ring = isSelected ? ' ring-2 ring-offset-1 ring-[var(--color-primary)]' : '';
    switch (category) {
      case 'grammar':
        return `rounded px-1 py-0.5 bg-rose-100 text-rose-900 underline decoration-rose-500 decoration-2 underline-offset-2 cursor-pointer${ring}`;
      case 'spelling':
        return `rounded px-1 py-0.5 bg-amber-100 text-amber-950 underline decoration-amber-500 decoration-2 underline-offset-2 cursor-pointer${ring}`;
      case 'vocabulary':
        return `rounded px-1 py-0.5 bg-sky-100 text-sky-950 underline decoration-sky-500 decoration-2 underline-offset-2 cursor-pointer${ring}`;
      case 'style':
        return `rounded px-1 py-0.5 bg-purple-100 text-purple-950 underline decoration-purple-500 decoration-2 underline-offset-2 cursor-pointer${ring}`;
    }
  }

  protected categoryBadgeTone(category: WritingAnnotationCategory): 'danger' | 'warning' | 'primary' | 'neutral' {
    switch (category) {
      case 'grammar':
        return 'danger';
      case 'spelling':
        return 'warning';
      case 'style':
        return 'primary';
      default:
        return 'neutral';
    }
  }

  protected async onSubmitReview(): Promise<void> {
    const text = this.sourceText().trim();
    if (text.length < 5 || this.reviewing()) {
      return;
    }

    this.reviewing.set(true);
    this.errors.clear();
    this.selectedAnnotationIndex.set(null);

    const valid = this.context.begin();
    try {
      const review = await firstValueFrom(
        this.aiApi.createWritingReview({
          sourceText: text,
          targetLanguage: this.language(),
          instructionLocale: this.i18n.locale(),
          levelCode: this.selectedLevel(),
          writingType: this.selectedType(),
          sourceVersion: this.sourceVersion(),
        }),
      );
      if (!valid()) return;
      this.currentReview.set(review);
      if (review.annotations.length > 0) {
        this.selectedAnnotationIndex.set(0);
      }
      this.history.reload();
      this.quotaSource.reload();
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    } finally {
      if (valid()) this.reviewing.set(false);
    }
  }

  protected async onSelectHistoryReview(summary: WritingReviewSummaryDto): Promise<void> {
    if (this.reviewing()) return;
    this.errors.clear();
    const valid = this.context.begin();
    try {
      const review = await firstValueFrom(this.aiApi.getWritingReview(summary.id));
      if (!valid()) return;
      this.currentReview.set(review);
      this.sourceText.set(review.sourceText);
      this.sourceVersion.set(review.sourceVersion);
      this.selectedAnnotationIndex.set(review.annotations.length > 0 ? 0 : null);
    } catch (err: unknown) {
      if (valid()) this.errors.show(err);
    }
  }

  protected async onCopyCorrected(): Promise<void> {
    const corrected = this.currentReview()?.correctedText;
    if (!corrected || typeof navigator === 'undefined' || !navigator.clipboard) {
      return;
    }
    try {
      await navigator.clipboard.writeText(corrected);
      this.copied.set(true);
      setTimeout(() => this.copied.set(false), 1800);
    } catch {
      // Clipboard API unavailable
    }
  }
}
