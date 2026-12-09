import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { extractApiError } from '../../../core/api/api-error.model';
import { firstValueFrom } from 'rxjs';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import {
  parseHandbookJson,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiIconName,
  UiInput,
  UiLessonHandbook,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../shared/ui';
import {
  AdminCmsApiService,
  BlueprintLessonDto,
  BlueprintModuleDto,
  CourseBlueprintResponseDto,
  ExtractSourceResponseDto,
} from '../admin-cms-api.service';
import { LessonBlockEditorComponent } from './lesson-block-editor/lesson-block-editor';

interface AudienceCardOption {
  readonly value: string;
  readonly labelKey: string;
  readonly descKey: string;
  readonly icon: UiIconName;
}

@Component({
  selector: 'll-admin-ai-course-studio-page',
  imports: [
    LessonBlockEditorComponent,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiLessonHandbook,
    UiPageHeader,
    UiSelect,
    UiTextarea,
  ],
  template: `
    <section class="space-y-6 pb-8">
      <ll-page-header
        [title]="'studio.aiCourseStudioTitle' | t"
        [subtitle]="'studio.aiCourseStudioSubtitle' | t"
      >
        <ll-icon headerIcon name="sparkles" [size]="22" />
        <a
          headerActions
          routerLink="/admin/courses"
          class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] px-3.5 py-2 text-xs font-bold text-[var(--color-text-primary)] hover:border-[var(--color-primary)]"
        >
          <ll-icon name="chevron-left" [size]="14" />
          {{ 'nav.adminCourses' | t }}
        </a>
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- STEP 1: Source Material Upload + Audience & Structure Config -->
      @if (!blueprint()) {
        <div class="grid gap-6 lg:grid-cols-12 items-start">
          <!-- Left: File Dropzone + Extracted/Pasted Material -->
          <div class="lg:col-span-7 min-w-0 space-y-5">
            <ll-card padding="lg">
              <div class="space-y-4">
                <div class="flex items-center justify-between gap-2">
                  <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                    <ll-icon name="upload" [size]="18" class="text-[var(--color-primary)]" />
                    {{ 'studio.step1MaterialTitle' | t }}
                  </h2>
                  <ll-badge tone="primary">.pptx · .docx · .pdf · .md · .txt</ll-badge>
                </div>

                <!-- Drag-and-Drop File Upload Zone -->
                <div
                  (dragover)="onDragOver($event)"
                  (dragleave)="draggingOver.set(false)"
                  (drop)="onFileDrop($event)"
                  class="rounded-2xl border-2 border-dashed p-6 text-center transition-all space-y-3"
                  [class]="
                    draggingOver()
                      ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/40'
                      : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)]/70 hover:border-[var(--color-primary)]/60'
                  "
                >
                  <span class="mx-auto inline-flex h-12 w-12 items-center justify-center rounded-2xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]">
                    <ll-icon name="file-text" [size]="24" />
                  </span>
                  <div class="space-y-1">
                    <p class="text-sm font-bold text-[var(--color-text-primary)]">
                      {{ 'studio.dropzoneHeading' | t }}
                    </p>
                    <p class="text-xs text-[var(--color-text-secondary)]">
                      {{ 'studio.dropzoneSubtitle' | t }}
                    </p>
                  </div>
                  <div class="flex flex-wrap items-center justify-center gap-2 pt-1">
                    <label class="inline-flex items-center gap-2 rounded-xl bg-gradient-to-r from-[var(--color-primary-start)] to-[var(--color-primary)] px-4 py-2 text-xs font-bold text-white shadow-sm hover:opacity-95 cursor-pointer">
                      <ll-icon name="upload" [size]="14" />
                      <span>{{ extracting() ? ('common.loading' | t) : ('studio.chooseFileBtn' | t) }}</span>
                      <input
                        id="ai-studio-file-input"
                        type="file"
                        accept=".pptx,.docx,.pdf,.md,.txt,.csv,.json"
                        class="sr-only"
                        (change)="onFileSelected($event)"
                      />
                    </label>
                    <ll-button size="sm" variant="secondary" (clicked)="fillSampleSyllabus()">
                      <ll-icon name="sparkles" [size]="13" />
                      {{ 'studio.loadSampleMaterialBtn' | t }}
                    </ll-button>
                  </div>

                  @if (extractedInfo(); as info) {
                    <div class="mt-3 rounded-xl border border-[var(--color-success)]/35 bg-[var(--color-success-soft)]/40 px-3.5 py-2.5 text-left text-xs space-y-1">
                      <div class="flex flex-wrap items-center justify-between gap-2">
                        <span class="font-bold text-[var(--color-text-primary)] flex items-center gap-1.5">
                          <ll-icon name="check-circle" [size]="14" class="text-[var(--color-success)]" />
                          {{ info.fileName }}
                        </span>
                        <ll-badge tone="success">{{ info.unitCount }} {{ info.unitLabel }} · {{ info.characterCount }} chars</ll-badge>
                      </div>
                      @for (w of info.warnings; track w) {
                        <p class="text-[11px] text-[var(--color-warning)]">{{ w }}</p>
                      }
                    </div>
                  }
                </div>

                <ll-field [label]="'studio.courseTopicLabel' | t" fieldId="ai-course-title" [required]="true">
                  <ll-input
                    inputId="ai-course-title"
                    [(value)]="sourceTitle"
                    [placeholder]="'studio.courseTopicPlaceholder' | t"
                  />
                </ll-field>

                <ll-field
                  [label]="'studio.extractedOrPastedLabel' | t"
                  fieldId="ai-course-source"
                  [required]="true"
                  [hint]="'studio.extractedOrPastedHint' | t"
                >
                  <ll-textarea
                    inputId="ai-course-source"
                    [rows]="9"
                    [(value)]="sourceText"
                    [placeholder]="'studio.sourceNotesPlaceholder' | t"
                  />
                </ll-field>
              </div>
            </ll-card>
          </div>

          <!-- Right: Audience, Level, Style & Generate CTA -->
          <div class="lg:col-span-5 space-y-5">
            <ll-card padding="lg">
              <div class="space-y-5">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="sliders" [size]="18" class="text-[var(--color-primary)]" />
                  {{ 'studio.step2AudienceTitle' | t }}
                </h2>

                <!-- Visual Audience Selector Cards -->
                <div class="space-y-2">
                  <span class="block text-xs font-bold text-[var(--color-text-secondary)]">
                    {{ 'studio.audienceLabel' | t }}
                  </span>
                  <div class="grid grid-cols-2 gap-2.5">
                    @for (aud of audienceCards; track aud.value) {
                      <button
                        type="button"
                        (click)="targetAudience.set(aud.value)"
                        [attr.aria-pressed]="targetAudience() === aud.value"
                        class="rounded-2xl border p-3 text-left transition-all space-y-1 cursor-pointer"
                        [class]="
                          targetAudience() === aud.value
                            ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/45 shadow-2xs'
                            : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)] hover:border-[var(--color-primary)]/50'
                        "
                      >
                        <div class="flex items-center gap-2">
                          <ll-icon [name]="aud.icon" [size]="16" class="text-[var(--color-primary)]" />
                          <span class="text-xs font-extrabold text-[var(--color-text-primary)]">{{ aud.labelKey | t }}</span>
                        </div>
                        <p class="text-[11px] text-[var(--color-text-secondary)] leading-snug">{{ aud.descKey | t }}</p>
                      </button>
                    }
                  </div>
                </div>

                <div class="grid gap-3 sm:grid-cols-2">
                  <ll-field [label]="'admin.targetLanguage' | t" fieldId="ai-lang">
                    <ll-select inputId="ai-lang" [options]="languageOptions()" [(value)]="targetLanguage" />
                  </ll-field>
                  <ll-field [label]="'admin.instructionLocale' | t" fieldId="ai-locale">
                    <ll-select inputId="ai-locale" [options]="localeOptions" [(value)]="instructionLocale" />
                  </ll-field>
                </div>

                <div class="grid gap-3 sm:grid-cols-2">
                  <ll-field [label]="'admin.levelCode' | t" fieldId="ai-level">
                    <ll-select inputId="ai-level" [options]="levelOptions" [(value)]="levelCode" />
                  </ll-field>
                  <ll-field [label]="'studio.styleLabel' | t" fieldId="ai-style">
                    <ll-select inputId="ai-style" [options]="styleOptions" [(value)]="pedagogicalStyle" />
                  </ll-field>
                </div>

                <div class="grid gap-3 sm:grid-cols-2">
                  <ll-field [label]="'studio.modulesCountLabel' | t" fieldId="ai-mod-cnt">
                    <ll-input type="number" min="1" step="1" inputId="ai-mod-cnt" [placeholder]="'studio.fromSource' | t" [(value)]="desiredModules" />
                  </ll-field>
                  <ll-field [label]="'studio.lessonsPerModuleLabel' | t" fieldId="ai-les-cnt">
                    <ll-input type="number" min="1" step="1" inputId="ai-les-cnt" [placeholder]="'studio.fromSource' | t" [(value)]="lessonsPerModule" />
                  </ll-field>
                </div>

                <ll-field [label]="'studio.extraInstructionsLabel' | t" fieldId="ai-extra">
                  <ll-textarea
                    inputId="ai-extra"
                    [rows]="2"
                    [(value)]="additionalInstructions"
                    [placeholder]="'studio.extraInstructionsPlaceholder' | t"
                  />
                </ll-field>

                <ll-button
                  variant="primary"
                  [fullWidth]="true"
                  [loading]="generating()"
                  [disabled]="!validCounts() || extracting() || !sourceTitle().trim() || sourceText().trim().length < 10"
                  (clicked)="generateBlueprint()"
                >
                  <ll-icon name="sparkles" [size]="16" />
                  {{ generating() ? ('studio.generatingBlueprintStatus' | t) : ('studio.generateBlueprintBtn' | t) }}
                </ll-button>
              </div>
            </ll-card>
          </div>
        </div>
      } @else {
        <!-- STEP 2: INTERACTIVE BLUEPRINT PREVIEW + VISUAL BLOCK STUDIO + COMMIT -->
        <ll-card padding="lg">
          <div class="space-y-4">
            <div class="flex flex-wrap items-center justify-between gap-3 pb-4 border-b border-[var(--color-border)]">
              <div class="space-y-1">
                <div class="flex flex-wrap items-center gap-2">
                  <ll-badge tone="success">{{ 'studio.lessonsReady' | t }} {{ readyCount() }}/{{ lessonCount() }}</ll-badge>
                  <ll-badge tone="primary">{{ blueprint()!.levelCode }}</ll-badge>
                  <ll-badge tone="neutral">{{ blueprint()!.providerName }} · {{ blueprint()!.modelName }}</ll-badge>
                </div>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'studio.previewEditBeforeCommitHint' | t }}
                </p>
              </div>

              <div class="flex flex-wrap items-center gap-2">
                <ll-button size="sm" variant="secondary" [disabled]="generating() || committing()" (clicked)="blueprint.set(null)">
                  <ll-icon name="chevron-left" [size]="14" />
                  {{ 'studio.backToMaterialBtn' | t }}
                </ll-button>
                @if (!generating() && readyCount() < lessonCount()) {
                  <ll-button (clicked)="fillMissingLessons()">{{ 'studio.resumeLessons' | t }}</ll-button>
                }
                <ll-button variant="primary" [disabled]="readyCount() !== lessonCount() || generating()" [loading]="committing()" (clicked)="commitBlueprint()">
                  <ll-icon name="rocket" [size]="15" />
                  {{ 'studio.commitCourseToCmsBtn' | t }}
                </ll-button>
              </div>
            </div>

            <div class="grid gap-3 md:grid-cols-3">
              <ll-field [label]="'admin.courseTitle' | t" fieldId="bp-title">
                <ll-input inputId="bp-title" [value]="blueprint()!.title" (valueChange)="updateBlueprintMeta('title', $event)" />
              </ll-field>
              <ll-field [label]="'admin.slug' | t" fieldId="bp-slug">
                <ll-input inputId="bp-slug" [value]="blueprint()!.slug" (valueChange)="updateBlueprintMeta('slug', $event)" />
              </ll-field>
              <ll-field [label]="'admin.summary' | t" fieldId="bp-summary">
                <ll-input inputId="bp-summary" [value]="blueprint()!.summary" (valueChange)="updateBlueprintMeta('summary', $event)" />
              </ll-field>
            </div>
          </div>
        </ll-card>

        <div class="grid gap-6 xl:grid-cols-12 items-start">
          <!-- Left: Generated Course Tree (Modules -> Lessons) -->
          <div class="xl:col-span-4 space-y-3">
            @for (mod of blueprint()!.modules; track $index; let mIdx = $index) {
              <ll-card>
                <div class="space-y-3">
                  <div class="flex items-center gap-2">
                    <ll-badge tone="primary">M{{ mIdx + 1 }}</ll-badge>
                    <ll-input
                      size="sm"
                      [value]="mod.title"
                      (valueChange)="updateModuleTitle(mIdx, $event)"
                    />
                  </div>
                  <div class="space-y-1.5">
                    @for (les of mod.lessons; track $index; let lIdx = $index) {
                      <button
                        type="button"
                        (click)="selectLesson(mIdx, lIdx)"
                        class="w-full rounded-xl border px-3 py-2.5 text-left transition-all flex items-center justify-between gap-2 cursor-pointer"
                        [class]="
                          selectedModuleIdx() === mIdx && selectedLessonIdx() === lIdx
                            ? 'border-[var(--color-primary)] bg-[var(--color-primary-soft)]/45 font-bold text-[var(--color-text-primary)]'
                            : 'border-[var(--color-border)] bg-[var(--color-surface-canvas)] text-[var(--color-text-secondary)] hover:border-[var(--color-primary)]/50'
                        "
                      >
                        <span class="min-w-0">
                          <span class="block text-xs font-bold text-[var(--color-text-primary)] truncate">
                            {{ mIdx + 1 }}.{{ lIdx + 1 }} {{ les.title }}
                          </span>
                          <span class="block text-[11px] text-[var(--color-text-muted)] truncate">{{ les.summary }}</span>
                        </span>
                        <ll-icon name="chevron-right" [size]="14" class="shrink-0" />
                      </button>
                    }
                  </div>
                </div>
              </ll-card>
            }
          </div>

          <!-- Right: Live Student Preview OR Embedded Visual Block Studio for Selected Lesson -->
          <div class="xl:col-span-8 min-w-0 space-y-4">
            @if (activeLesson(); as les) {
              <div class="flex flex-wrap items-center justify-between gap-3">
                <div class="inline-flex rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-card)] p-0.5 text-xs font-bold">
                  <button
                    type="button"
                    (click)="lessonPaneMode.set('preview')"
                    class="inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 cursor-pointer"
                    [class]="lessonPaneMode() === 'preview' ? 'bg-[var(--color-primary)] text-white' : 'text-[var(--color-text-secondary)]'"
                  >
                    <ll-icon name="eye" [size]="14" />
                    {{ 'studio.studentPreviewTab' | t }}
                  </button>
                  <button
                    type="button"
                    (click)="lessonPaneMode.set('edit')"
                    class="inline-flex items-center gap-1.5 rounded-lg px-3 py-1.5 cursor-pointer"
                    [class]="lessonPaneMode() === 'edit' ? 'bg-[var(--color-primary)] text-white' : 'text-[var(--color-text-secondary)]'"
                  >
                    <ll-icon name="edit" [size]="14" />
                    {{ 'studio.editBlocksTab' | t }}
                  </button>
                </div>

                <ll-input
                  size="sm"
                  class="max-w-xs"
                  [value]="les.title"
                  (valueChange)="updateActiveLessonField('title', $event)"
                />
              </div>

              @if (!les.contentJson) {
                <p role="status">{{ 'studio.lessonPending' | t }}</p>
              } @else if (lessonPaneMode() === 'preview') {
                @if (activeHandbook(); as hb) {
                  <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4">
                    <ll-lesson-handbook
                      [handbook]="hb"
                      [title]="les.title"
                      [summary]="les.summary"
                      [moduleTitle]="activeModule()?.title || ''"
                      [targetLanguage]="blueprint()!.targetLanguage"
                      [lessonId]="'preview-' + selectedModuleIdx() + '-' + selectedLessonIdx()"
                    />
                  </div>
                }
              } @else {
                <ll-lesson-block-editor
                  [embeddedMode]="true"
                  [externalTitle]="les.title"
                  [externalSummary]="les.summary"
                  [externalContentJson]="les.contentJson"
                  [targetLanguage]="blueprint()!.targetLanguage"
                  [levelCode]="blueprint()!.levelCode"
                  [moduleTitle]="activeModule()?.title || ''"
                  (contentJsonChange)="updateActiveLessonField('contentJson', $event)"
                />
              }
            }
          </div>
        </div>
      }
    </section>
  `,
})
export class AdminAiCourseStudioPage {
  private readonly cmsApi = inject(AdminCmsApiService);
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  private readonly router = inject(Router);

  protected readonly audienceCards: readonly AudienceCardOption[] = [
    { value: 'kids', labelKey: 'studio.audKids', descKey: 'studio.audKidsDesc', icon: 'sparkles' },
    { value: 'teens', labelKey: 'studio.audTeens', descKey: 'studio.audTeensDesc', icon: 'flame' },
    { value: 'adults', labelKey: 'studio.audAdults', descKey: 'studio.audAdultsDesc', icon: 'users' },
    { value: 'business', labelKey: 'studio.audBusiness', descKey: 'studio.audBusinessDesc', icon: 'target' },
  ];

  protected readonly localeOptions: readonly UiSelectOption[] = [
    { value: 'uk', label: 'Українська (uk)' },
    { value: 'en', label: 'English (en)' },
  ];

  protected readonly levelOptions: readonly UiSelectOption[] = ['A1', 'A2', 'B1', 'B2', 'C1', 'C2'].map((l) => ({
    value: l,
    label: l,
  }));

  protected readonly styleOptions: readonly UiSelectOption[] = [
    { value: 'playful', label: 'Ігровий та живий' },
    { value: 'practical', label: 'Практичний на щодень' },
    { value: 'travel-culture', label: 'Подорожі та культура' },
    { value: 'academic', label: 'Структурований академічний' },
  ];

  protected readonly languageOptions = computed<readonly UiSelectOption[]>(() => {
    const langs = this.languageStore.languages();
    return langs.length > 0
      ? langs.map((l) => ({ value: l.code, label: `${l.nativeName} (${l.code})` }))
      : [{ value: 'es', label: 'Español (es)' }];
  });

  // Step 1 signals
  protected readonly sourceTitle = signal('');
  protected readonly sourceText = signal('');
  protected readonly targetLanguage = signal('es');
  protected readonly instructionLocale = signal<string>(this.i18n.locale());
  protected readonly levelCode = signal('A1');
  protected readonly targetAudience = signal('adults');
  protected readonly pedagogicalStyle = signal('practical');
  protected readonly desiredModules = signal('');
  protected readonly lessonsPerModule = signal('');
  protected readonly additionalInstructions = signal('');

  protected readonly draggingOver = signal(false);
  protected readonly extracting = signal(false);
  protected readonly extractedInfo = signal<ExtractSourceResponseDto | null>(null);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly validCounts = computed(() => [this.desiredModules(), this.lessonsPerModule()]
    .every(value => value === '' || /^[1-9]\d*$/.test(value) && Number.isSafeInteger(Number(value))));
  protected readonly lessonCount = computed(() => this.blueprint()?.modules.reduce((n, m) => n + m.lessons.length, 0) ?? 0);
  protected readonly readyCount = computed(() => this.blueprint()?.modules.reduce((n, m) => n + m.lessons.filter(l => l.contentJson).length, 0) ?? 0);
  protected readonly generating = signal(false);
  protected readonly committing = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  // Step 2 blueprint preview signals
  protected readonly blueprint = signal<CourseBlueprintResponseDto | null>(null);
  protected readonly selectedModuleIdx = signal(0);
  protected readonly selectedLessonIdx = signal(0);
  protected readonly lessonPaneMode = signal<'preview' | 'edit'>('preview');

  protected readonly activeModule = computed<BlueprintModuleDto | null>(
    () => this.blueprint()?.modules[this.selectedModuleIdx()] ?? null,
  );
  protected readonly activeLesson = computed<BlueprintLessonDto | null>(
    () => this.activeModule()?.lessons[this.selectedLessonIdx()] ?? null,
  );
  protected readonly activeHandbook = computed(() =>
    parseHandbookJson(this.activeLesson()?.contentJson ?? null),
  );

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.draggingOver.set(true);
  }

  protected onFileDrop(event: DragEvent): void {
    event.preventDefault();
    this.draggingOver.set(false);
    const file = event.dataTransfer?.files?.[0];
    if (file) {
      void this.handleFileUpload(file);
    }
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) {
      void this.handleFileUpload(file);
    }
    input.value = '';
  }

  protected fillSampleSyllabus(): void {
    this.sourceTitle.set('Іспанська для подорожі в Барселону (A1)');
    this.sourceText.set(
      [
        '--- Slide 1: Привітання та знайомство ---',
        '¡Hola! Buenos días / Buenas tardes. Me llamo Ana. Soy de Ucrania.',
        'Ввічливі форми: por favor, gracias, perdón, con permiso.',
        '',
        '--- Slide 2: У кав’ярні та ресторані ---',
        'Quisiera un café con leche y una tortilla española, por favor.',
        '¿Cuánto cuesta? La cuenta, por favor. ¡Está delicioso!',
      ].join('\n'),
    );
  }

  private async handleFileUpload(file: File): Promise<void> {
    this.extracting.set(true);
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(this.cmsApi.extractStudioSource(file));
      this.extractedInfo.set(res);
      this.sourceText.set(res.extractedText);
      if (!this.sourceTitle().trim()) {
        this.sourceTitle.set(file.name.replace(/\.[^.]+$/, '').replace(/[_-]+/g, ' '));
      }
      this.feedbackTone.set('success');
      this.feedback.set(`Успішно оброблено ${res.fileName}: витягнуто ${res.unitCount} ${res.unitLabel}.`);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.extracting.set(false);
    }
  }

  protected async generateBlueprint(): Promise<void> {
    this.generating.set(true);
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(
        this.cmsApi.generateCourseBlueprint({
          sourceTitle: this.sourceTitle().trim(),
          sourceText: this.sourceText().trim(),
          targetLanguage: this.targetLanguage(),
          instructionLocale: this.instructionLocale(),
          levelCode: this.levelCode(),
          targetAudience: this.targetAudience(),
          pedagogicalStyle: this.pedagogicalStyle(),
          outlineOnly: true,
          desiredModulesCount: Number(this.desiredModules()),
          lessonsPerModule: Number(this.lessonsPerModule()),
          additionalInstructions: this.additionalInstructions().trim() || null,
        }).pipe(takeUntilDestroyed(this.destroyRef)),
      );
      this.blueprint.set(res);
      this.selectedModuleIdx.set(0);
      this.selectedLessonIdx.set(0);
      this.lessonPaneMode.set('preview');
      await this.fillMissingLessons();
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.generating.set(false);
    }
  }

  protected async fillMissingLessons(): Promise<void> {
    const plan = this.blueprint();
    if (!plan) return;
    this.generating.set(true);
    this.feedback.set(null);
    try {
      for (const [mi, module] of plan.modules.entries()) {
        for (const [li, lesson] of module.lessons.entries()) {
          if (lesson.contentJson || this.destroyRef.destroyed) continue;
          const result = await firstValueFrom(this.cmsApi.generateLessonBlocks({
            topicOrTitle: lesson.title,
            sourceText: this.sourceText(),
            moduleTitle: module.title,
            lessonFocus: [module.summary, lesson.summary, this.additionalInstructions()].filter(Boolean).join('\n'),
            levelCode: plan.levelCode,
            targetLanguage: plan.targetLanguage,
            instructionLocale: plan.instructionLocale,
            targetAudience: plan.targetAudience,
            pedagogicalStyle: plan.pedagogicalStyle,
            existingHandbookJson: null,
          }).pipe(takeUntilDestroyed(this.destroyRef)));
          this.blueprint.update(bp => bp && ({
            ...bp, providerName: result.providerName, modelName: result.modelName,
            modules: bp.modules.map((m, i) => i !== mi ? m : ({
              ...m, lessons: m.lessons.map((l, j) => j !== li ? l : ({
                ...l, summary: result.summary, contentJson: result.contentJson,
                theoryText: result.theoryText, examplesText: result.examplesText,
              })),
            })),
          }));
        }
      }
    } catch (error) {
      if (!this.destroyRef.destroyed) this.showError(error);
    } finally {
      this.generating.set(false);
    }
  }

  protected selectLesson(mIdx: number, lIdx: number): void {
    this.selectedModuleIdx.set(mIdx);
    this.selectedLessonIdx.set(lIdx);
  }

  protected updateBlueprintMeta(field: 'title' | 'slug' | 'summary', value: string): void {
    this.blueprint.update((bp) => (bp ? { ...bp, [field]: value } : null));
  }

  protected updateModuleTitle(mIdx: number, value: string): void {
    this.blueprint.update((bp) => {
      if (!bp) return null;
      const modules = bp.modules.map((m, idx) => (idx === mIdx ? { ...m, title: value } : m));
      return { ...bp, modules };
    });
  }

  protected updateActiveLessonField(field: 'title' | 'summary' | 'contentJson', value: string): void {
    const mIdx = this.selectedModuleIdx();
    const lIdx = this.selectedLessonIdx();
    this.blueprint.update((bp) => {
      if (!bp) return null;
      const modules = bp.modules.map((m, mi) => {
        if (mi !== mIdx) return m;
        return {
          ...m,
          lessons: m.lessons.map((l, li) => (li === lIdx ? { ...l, [field]: value } : l)),
        };
      });
      return { ...bp, modules };
    });
  }

  protected async commitBlueprint(): Promise<void> {
    const bp = this.blueprint();
    if (!bp) return;
    this.committing.set(true);
    this.feedback.set(null);
    try {
      const committed = await firstValueFrom(
        this.cmsApi.commitCourseBlueprint({
          title: bp.title,
          slug: bp.slug,
          summary: bp.summary,
          targetLanguage: bp.targetLanguage,
          instructionLocale: bp.instructionLocale,
          levelCode: bp.levelCode,
          targetAudience: bp.targetAudience,
          pedagogicalStyle: bp.pedagogicalStyle,
          modules: bp.modules,
        }),
      );
      await this.router.navigate(['/admin/courses', committed.courseId]);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.committing.set(false);
    }
  }

  private showError(err: unknown): void {
    this.feedbackTone.set('error');
    this.feedback.set(extractApiError(err, 'Помилка виконання запиту.'));
  }
}
