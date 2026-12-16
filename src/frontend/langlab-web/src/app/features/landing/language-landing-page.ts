import { Component, computed, effect, inject, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { extractApiError } from '../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { BillingApiService, PublicDemoTranslateResponse } from '../../core/billing/billing-api.service';
import { I18nStore } from '../../core/i18n/i18n.store';
import { TranslatePipe } from '../../core/i18n/translate.pipe';
import { SeoMetaService } from '../../core/seo/seo-meta.service';
import { LessonReader } from '../../shared/ui/lesson-reader/lesson-reader';
import { parseHandbookJson } from '../../shared/ui/lesson-handbook/handbook.models';
import { UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiLink, UiStateBox, UiTextarea } from '../../shared/ui';
import { UiLessonHandbook } from '../../shared/ui/lesson-handbook/ui-lesson-handbook';

@Component({
  selector: 'll-language-landing-page',
  imports: [
    LessonReader,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiIcon,
    UiLessonHandbook,
    UiLink,
    UiStateBox,
    UiTextarea,
  ],
  template: `
    <section class="max-w-6xl mx-auto px-4 py-10 space-y-10">
      @if (demoResource.isLoading()) {
        <ll-state-box kind="loading" [title]="'common.loading' | t" />
      } @else if (demo(); as d) {
        <!-- SEO Hero -->
        <header class="rounded-3xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-6 sm:p-10 shadow-sm space-y-5">
          <div class="flex flex-wrap items-center gap-2">
            <ll-badge tone="primary">A1–C2</ll-badge>
            <ll-badge tone="success">{{ d.publishedCoursesCount }} {{ 'nav.courses' | t }}</ll-badge>
            <ll-badge tone="neutral">{{ d.publishedLessonsCount }} {{ 'demo.lessonsReady' | t }}</ll-badge>
          </div>

          <h1 class="text-3xl sm:text-4xl font-extrabold tracking-tight text-[var(--color-text-primary)]">
            {{ 'demo.heroTitle' | t: { language: d.nativeName } }}
          </h1>
          <p class="max-w-2xl text-base text-[var(--color-text-secondary)]">
            {{ 'demo.heroSubtitle' | t: { language: d.nativeName } }}
          </p>

          <div class="flex flex-wrap items-center gap-3 pt-1">
            <a
              [routerLink]="['/auth/register']"
              [queryParams]="{ lang: d.code }"
              class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-5 py-3 text-sm font-bold text-white shadow-sm hover:opacity-95"
            >
              <ll-icon name="rocket" [size]="16" />
              {{ 'demo.saveProgressCta' | t }}
            </a>
            <ll-link to="/courses" variant="secondary" size="md">
              {{ 'landing.secondaryCta' | t }}
            </ll-link>
          </div>
        </header>

        <!-- Interactive Guest Translator (#54 [X05]) -->
        <ll-card>
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <h2 class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="sparkles" [size]="18" class="text-[var(--color-primary)]" />
                {{ 'demo.guestTranslatorTitle' | t }}
              </h2>
              <ll-badge tone="neutral">{{ guestInput().length }} / 180</ll-badge>
            </div>

            <div class="grid gap-4 lg:grid-cols-2">
              <div class="space-y-3">
                <ll-textarea
                  [rows]="3"
                  [(value)]="guestInput"
                  [placeholder]="'demo.guestTranslatorPlaceholder' | t"
                />
                <div class="flex flex-wrap items-center justify-between gap-2">
                  <div class="flex flex-wrap gap-1.5">
                    @for (sample of samplePhrases; track sample) {
                      <button
                        type="button"
                        (click)="guestInput.set(sample)"
                        class="rounded-lg border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-2.5 py-1 text-xs font-medium hover:border-[var(--color-primary)] cursor-pointer"
                      >
                        {{ sample }}
                      </button>
                    }
                  </div>
                  <ll-button
                    variant="primary"
                    size="sm"
                    [loading]="translating()"
                    [disabled]="!guestInput().trim() || guestInput().length > 180"
                    (clicked)="runGuestTranslate()"
                  >
                    <ll-icon name="swap" [size]="14" />
                    {{ 'demo.translateBtn' | t }}
                  </ll-button>
                </div>
              </div>

              <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 flex flex-col justify-center">
                @if (translateError(); as err) {
                  <ll-alert tone="error" [message]="err" />
                } @else if (translation(); as tr) {
                  <div class="space-y-2">
                    <div class="text-xs font-bold uppercase text-[var(--color-primary)]">{{ tr.targetLanguage }}</div>
                    <p class="text-lg font-extrabold text-[var(--color-text-primary)]" [attr.lang]="tr.targetLanguage">
                      {{ tr.translation }}
                    </p>
                    @if (tr.explanation) {
                      <p class="text-xs text-[var(--color-text-secondary)]">{{ tr.explanation }}</p>
                    }
                  </div>
                } @else {
                  <p class="text-sm text-[var(--color-text-muted)] text-center">
                    {{ 'demo.guestTranslatorEmpty' | t }}
                  </p>
                }
              </div>
            </div>
          </div>
        </ll-card>

        <!-- Interactive Guest Mini-Lesson (reusing <ll-lesson-handbook>) -->
        @if (d.demoLesson; as lesson) {
          <div class="space-y-4" id="demo-lesson">
            <div class="flex flex-wrap items-center justify-between gap-2">
              <div>
                <h2 class="text-xl font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="book-open" [size]="20" class="text-[var(--color-primary)]" />
                  {{ 'demo.miniLessonHeading' | t }}
                </h2>
                <p class="text-sm text-[var(--color-text-secondary)]">
                  {{ lesson.courseTitle }} · {{ lesson.levelCode }}
                </p>
              </div>
              <a
                [routerLink]="['/auth/register']"
                [queryParams]="{ lang: d.code }"
                class="inline-flex items-center gap-1.5 text-sm font-bold text-[var(--color-primary)] hover:underline"
              >
                {{ 'demo.unlockFullCourse' | t }} →
              </a>
            </div>

            @if (handbookDoc(); as doc) {
              @defer (on viewport) {
                <ll-lesson-handbook mode="demo"
                  [handbook]="doc"
                  [title]="lesson.title"
                  [summary]="lesson.summary"
                  [moduleTitle]="lesson.courseTitle"
                  [targetLanguage]="d.code"
                  [lessonId]="lesson.lessonId"
                />
              } @placeholder {
                <div class="min-h-24" aria-busy="true"></div>
              } @error {
                <p role="alert">{{ 'common.errorGeneric' | t }}</p>
              }
            } @else {
              @defer (on viewport) {
                <ll-lesson-reader
                  [title]="lesson.title"
                  [summary]="lesson.summary"
                  [moduleTitle]="lesson.courseTitle"
                  [targetLanguage]="d.code"
                  [theoryText]="lesson.theoryText"
                  [examplesText]="lesson.examplesText"
                  [previewMode]="true"
                />
              } @placeholder {
                <div class="min-h-24" aria-busy="true"></div>
              } @error {
                <p role="alert">{{ 'common.errorGeneric' | t }}</p>
              }
            }
          </div>
        }
      } @else {
        <ll-state-box kind="empty" [title]="'common.noResults' | t" />
      }
    </section>
  `,
})
export class LanguageLandingPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(BillingApiService);
  private readonly i18n = inject(I18nStore);
  private readonly seo = inject(SeoMetaService);

  private readonly parameters = toSignal(this.route.paramMap, { initialValue: this.route.snapshot.paramMap });
  protected readonly languageSlug = computed(() => this.parameters().get('languageSlug') ?? '');
  protected readonly guestInput = signal('Привіт, як справи?');
  protected readonly translating = signal(false);
  protected readonly translation = signal<PublicDemoTranslateResponse | null>(null);
  protected readonly translateError = signal<string | null>(null);

  protected readonly samplePhrases = [
    'Привіт, як справи?',
    'Доброго ранку! Де знаходиться вокзал?',
    'I would like a coffee with milk, please.',
  ] as const;

  protected readonly demoResource = rxResource({
    params: () => ({ slug: this.languageSlug(), locale: this.i18n.locale() }),
    stream: ({ params }) => this.api.getPublicLanguageDemo(params.slug),
  });

  protected readonly demo = computed(() => this.demoResource.hasValue() ? this.demoResource.value() : null);
  protected readonly handbookDoc = computed(() =>
    parseHandbookJson(this.demo()?.demoLesson?.contentJson ?? null, this.i18n.locale()),
  );

  constructor() {
    effect(() => {
      const d = this.demo();
      this.seo.demo.set(d ? { slug: this.languageSlug(), language: d.nativeName } : null);
    });
  }

  protected async runGuestTranslate(): Promise<void> {
    const d = this.demo();
    const text = this.guestInput().trim();
    if (!d || !text) return;
    this.translating.set(true);
    this.translateError.set(null);
    try {
      const locale = this.i18n.locale();
      const res = await firstValueFrom(
        this.api.translateGuestDemo({
          text,
          sourceLanguage: locale === 'uk' ? 'uk' : 'en',
          targetLanguage: d.code,
          instructionLocale: locale,
        }),
      );
      this.translation.set(res);
    } catch (err: unknown) {
      this.translateError.set(extractApiError(err, 'Rate limit or translation error.'));
    } finally {
      this.translating.set(false);
    }
  }
}
