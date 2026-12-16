import { SessionStore } from '../../../core/session/session.store';
import { LanguageRegistryStore, optionSelection } from '../../../core/languages/language-registry.store';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { AiApiService } from '../../../core/ai/ai-api.service';
import {
  AiQuotaSummaryDto,
  WritingAnnotationCategory,
  WritingAnnotationDto,
  WritingReviewDto,
  WritingReviewSummaryDto,
} from '../../../core/ai/ai.models';
import { isApiError } from '../../../core/api/api-error.model';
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
export class AiWritingPage implements OnInit {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly sessionStore = inject(SessionStore);
  private readonly aiApi = inject(AiApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly language = computed(() =>
    this.sessionStore.learningContext()?.language ?? this.languageStore.defaultLanguage()?.code ?? '',
  );

  protected readonly writingTypes = this.languageStore.writingTypes;
  protected readonly levels = this.languageStore.levels;
  protected readonly specialChars = computed(() => this.languageStore.findByCode(
    this.language(),
  ).specialChars);

  protected readonly selectedType = optionSelection(this.writingTypes);
  protected readonly selectedLevel = this.languageStore.levelSelection(true);
  protected readonly sourceText = signal('');
  protected readonly sourceVersion = signal(1);

  protected readonly currentReview = signal<WritingReviewDto | null>(null);
  protected readonly recentReviews = signal<readonly WritingReviewSummaryDto[]>([]);
  protected readonly selectedAnnotationIndex = signal<number | null>(null);
  protected readonly quota = signal<AiQuotaSummaryDto | null>(null);

  protected readonly reviewing = signal(false);
  protected readonly loadingHistory = signal(false);
  protected readonly copied = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly errorTraceId = signal<string | null>(null);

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

  protected readonly compactRemainingTokens = computed(() => {
    const tokens = this.quota()?.remainingTokens ?? 0;
    return tokens >= 1000 ? `${(tokens / 1000).toFixed(1)}k` : String(tokens);
  });

  ngOnInit(): void {
    void this.loadInitialData();
  }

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
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    this.selectedAnnotationIndex.set(null);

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
      this.currentReview.set(review);
      if (review.annotations.length > 0) {
        this.selectedAnnotationIndex.set(0);
      }
      void this.refreshHistory();
      void this.loadQuota();
    } catch (err: unknown) {
      this.applyError(err);
    } finally {
      this.reviewing.set(false);
    }
  }

  protected async onSelectHistoryReview(summary: WritingReviewSummaryDto): Promise<void> {
    this.errorMessage.set(null);
    this.errorTraceId.set(null);
    try {
      const review = await firstValueFrom(this.aiApi.getWritingReview(summary.id));
      this.currentReview.set(review);
      this.sourceText.set(review.sourceText);
      this.sourceVersion.set(review.sourceVersion);
      this.selectedAnnotationIndex.set(review.annotations.length > 0 ? 0 : null);
    } catch (err: unknown) {
      this.applyError(err);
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

  private async loadInitialData(): Promise<void> {
    this.loadingHistory.set(true);
    try {
      const [history] = await Promise.all([
        firstValueFrom(this.aiApi.listWritingReviews(20)),
        this.loadQuota(),
      ]);
      this.recentReviews.set(history);
    } catch {
      // Non-critical history preload
    } finally {
      this.loadingHistory.set(false);
    }
  }

  private async refreshHistory(): Promise<void> {
    try {
      const history = await firstValueFrom(this.aiApi.listWritingReviews(20));
      this.recentReviews.set(history);
    } catch {
      // Non-blocking history refresh
    }
  }

  private async loadQuota(): Promise<void> {
    try {
      const q = await firstValueFrom(this.aiApi.getQuota('writing-coach'));
      this.quota.set(q);
    } catch {
      // Non-critical quota indicator
    }
  }

  private applyError(err: unknown): void {
    if (isApiError(err)) {
      this.errorMessage.set(err.detail || this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(err.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      this.errorTraceId.set(null);
    }
  }
}
