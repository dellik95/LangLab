import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, output, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import { SessionStore } from '../../../../core/session/session.store';
import {
  parseHandbookJson,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiLessonHandbook,
  UiTextarea,
} from '../../../../shared/ui';
import { AdminCmsApiService, LessonCmsDetailDto } from '../../admin-cms-api.service';

@Component({
  selector: 'll-lesson-block-editor',
  imports: [
    DatePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiLessonHandbook,
    UiTextarea,
  ],
  template: `
    <div class="space-y-4">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Editorial Review Workflow Bar (#28 [B03]) -->
      @if (lessonDetail(); as detail) {
        <ll-card>
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div class="flex flex-wrap items-center gap-2.5">
              <span class="inline-flex h-9 w-9 items-center justify-center rounded-xl bg-[var(--color-primary-soft)] text-[var(--color-primary)]">
                <ll-icon name="layers" [size]="18" />
              </span>
              <div>
                <div class="flex flex-wrap items-center gap-2">
                  <span class="font-extrabold text-sm text-[var(--color-text-primary)]">{{ detail.title }}</span>
                  <ll-badge [tone]="detail.status === 'Published' ? 'success' : 'warning'" [dot]="true">
                    {{ detail.status }}
                  </ll-badge>
                  <ll-badge [tone]="reviewTone(detail.reviewStatus)">
                    Review: {{ detail.reviewStatus }}
                  </ll-badge>
                </div>
                @if (detail.reviewComment) {
                  <p class="text-xs text-[var(--color-text-secondary)] mt-0.5">
                    {{ detail.reviewComment }}
                  </p>
                }
              </div>
            </div>

            <div class="flex flex-wrap items-center gap-2">
              <ll-button size="sm" variant="secondary" (clicked)="showRevisions.set(!showRevisions())">
                <ll-icon name="clock" [size]="14" />
                {{ 'admin.cmsRevisionsBtn' | t }} ({{ revisions().length }})
              </ll-button>

              @if (detail.reviewStatus === 'Draft' || detail.reviewStatus === 'Rejected') {
                <ll-button size="sm" variant="secondary" [disabled]="busy()" (clicked)="submitForReview()">
                  <ll-icon name="rocket" [size]="14" />
                  {{ 'admin.cmsSubmitReview' | t }}
                </ll-button>
              }

              @if (detail.reviewStatus === 'InReview') {
                <ll-button size="sm" variant="primary" [disabled]="busy()" (clicked)="approveReview()">
                  <ll-icon name="check-circle" [size]="14" />
                  {{ 'admin.cmsApproveReview' | t }}
                </ll-button>
                <ll-button size="sm" variant="danger" [disabled]="busy()" (clicked)="rejectReview()">
                  <ll-icon name="x-circle" [size]="14" />
                  {{ 'admin.cmsRejectReview' | t }}
                </ll-button>
              }

              @if (detail.reviewStatus !== 'Rejected') {
                <ll-button size="sm" variant="primary" [disabled]="busy()" (clicked)="publishCms()">
                  <ll-icon name="check" [size]="14" />
                  {{ 'admin.publish' | t }}
                </ll-button>
              }
            </div>
          </div>
        </ll-card>
      }

      <!-- Revision History Drawer -->
      @if (showRevisions()) {
        <ll-card>
          <div class="space-y-3">
            <div class="flex items-center justify-between gap-2">
              <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="clock" [size]="16" class="text-[var(--color-primary)]" />
                {{ 'admin.cmsRevisionHistoryTitle' | t }}
              </h3>
              <ll-button size="sm" variant="ghost" (clicked)="showRevisions.set(false)">
                <ll-icon name="x" [size]="14" />
              </ll-button>
            </div>
            <div class="space-y-2 max-h-60 overflow-y-auto">
              @for (rev of revisions(); track rev.id) {
                <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3 py-2 text-xs">
                  <div class="space-y-0.5">
                    <div class="flex items-center gap-2">
                      <span class="font-bold">Rev #{{ rev.revisionNumber }}</span>
                      @if (rev.isPublishedSnapshot) {
                        <ll-badge tone="success">Published</ll-badge>
                      }
                      <span class="text-[var(--color-text-secondary)]">{{ rev.changeSummary || rev.title }}</span>
                    </div>
                    <div class="text-[11px] text-[var(--color-text-muted)]">
                      {{ rev.createdAtUtc | date: 'short' }}
                    </div>
                  </div>
                  <ll-button size="sm" variant="secondary" [disabled]="busy()" (clicked)="restoreRevision(rev.id)">
                    <ll-icon name="rotate-ccw" [size]="13" />
                    {{ 'admin.cmsRestoreRevision' | t }}
                  </ll-button>
                </div>
              } @empty {
                <p class="text-xs text-[var(--color-text-muted)] py-3 text-center">
                  {{ 'common.noResults' | t }}
                </p>
              }
            </div>
          </div>
        </ll-card>
      }

      <!-- Split-Screen Block Editor + Live Student Preview -->
      <div class="grid gap-5 xl:grid-cols-12">
        <!-- Left: Editor Controls -->
        <div class="xl:col-span-6 space-y-4">
          <ll-card>
            <div class="space-y-4">
              <div class="flex flex-wrap items-center justify-between gap-2">
                <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="code" [size]="16" class="text-[var(--color-primary)]" />
                  {{ 'admin.cmsBlocksEditorTitle' | t }}
                </h3>
                <div class="flex items-center gap-1.5">
                  <ll-button size="sm" variant="secondary" (clicked)="insertSampleHandbook()">
                    <ll-icon name="sparkles" [size]="14" />
                    {{ 'admin.cmsInsertTemplate' | t }}
                  </ll-button>
                  <ll-button size="sm" variant="secondary" (clicked)="appendSection()">
                    <ll-icon name="plus" [size]="14" />
                    {{ 'admin.cmsAddSection' | t }}
                  </ll-button>
                </div>
              </div>

              <div class="grid gap-3 sm:grid-cols-2">
                <ll-field [label]="'admin.lessonTitle' | t" fieldId="cms-lesson-title">
                  <ll-input inputId="cms-lesson-title" [(value)]="title" />
                </ll-field>
                <ll-field [label]="'admin.cmsChangeSummary' | t" fieldId="cms-change-summary">
                  <ll-input
                    inputId="cms-change-summary"
                    [(value)]="changeSummary"
                    [placeholder]="'admin.cmsChangeSummaryPlaceholder' | t"
                  />
                </ll-field>
              </div>

              <ll-field [label]="'admin.lessonSummary' | t" fieldId="cms-lesson-summary">
                <ll-textarea inputId="cms-lesson-summary" [rows]="2" [(value)]="summary" />
              </ll-field>

              <ll-field
                [label]="'admin.cmsHandbookJsonLabel' | t"
                fieldId="cms-content-json"
                [hint]="'admin.cmsHandbookJsonHint' | t"
              >
                <ll-textarea
                  inputId="cms-content-json"
                  [rows]="14"
                  [monospace]="true"
                  [(value)]="contentJson"
                />
              </ll-field>

              <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                <label class="inline-flex items-center gap-2 text-xs font-semibold text-[var(--color-text-secondary)] cursor-pointer">
                  <input
                    type="checkbox"
                    [checked]="isDemoPreview()"
                    (change)="isDemoPreview.set($any($event.target).checked)"
                    class="h-4 w-4 rounded border-[var(--color-border)] accent-[var(--color-primary)]"
                  />
                  {{ 'admin.cmsDemoPreviewToggle' | t }}
                </label>

                <ll-button variant="primary" [loading]="busy()" (clicked)="saveBlocks()">
                  <ll-icon name="check" [size]="15" />
                  {{ 'admin.cmsSaveRevision' | t }}
                </ll-button>
              </div>
            </div>
          </ll-card>
        </div>

        <!-- Right: Live Student Handbook Preview -->
        <div class="xl:col-span-6 space-y-3">
          <div class="flex items-center justify-between">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="eye" [size]="16" class="text-[var(--color-primary)]" />
              {{ 'admin.cmsLivePreviewTitle' | t }}
            </h3>
            @if (parsedHandbook()) {
              <ll-badge tone="success">langlab.handbook.v1 OK</ll-badge>
            } @else if (contentJson().trim()) {
              <ll-badge tone="danger">Invalid JSON</ll-badge>
            }
          </div>

          <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-4 max-h-[760px] overflow-y-auto">
            @if (parsedHandbook(); as doc) {
              <ll-lesson-handbook
                [handbook]="doc"
                [title]="title()"
                [summary]="summary()"
                [moduleTitle]="moduleTitle()"
                [targetLanguage]="targetLanguage()"
                [lessonId]="lessonId()"
              />
            } @else {
              <div class="py-16 text-center space-y-2 text-sm text-[var(--color-text-secondary)]">
                <ll-icon name="book-open" [size]="28" class="mx-auto text-[var(--color-text-muted)]" />
                <p>{{ 'admin.cmsNoHandbookPreview' | t }}</p>
              </div>
            }
          </div>
        </div>
      </div>
    </div>
  `,
})
export class LessonBlockEditorComponent {
  private readonly cmsApi = inject(AdminCmsApiService);
  protected readonly session = inject(SessionStore);

  readonly lessonId = input.required<string>();
  readonly targetLanguage = input<string>('es');
  readonly moduleTitle = input<string>('');
  readonly saved = output<LessonCmsDetailDto>();

  protected readonly title = signal('');
  protected readonly summary = signal('');
  protected readonly contentJson = signal('');
  protected readonly changeSummary = signal('');
  protected readonly isDemoPreview = signal(false);
  protected readonly showRevisions = signal(false);
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  private readonly detailResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.cmsApi.getLessonDetail(params)),
  });

  private readonly revisionsResource = resource({
    params: () => this.lessonId(),
    loader: ({ params }) => firstValueFrom(this.cmsApi.getLessonRevisions(params)),
  });

  protected readonly lessonDetail = computed(() => this.detailResource.value() ?? null);
  protected readonly revisions = computed(() => this.revisionsResource.value() ?? []);
  protected readonly parsedHandbook = computed(() => parseHandbookJson(this.contentJson() || null));

  constructor() {
    effect(() => {
      const detail = this.lessonDetail();
      if (detail) {
        this.title.set(detail.title);
        this.summary.set(detail.summary);
        this.contentJson.set(detail.contentJson ?? '');
        this.isDemoPreview.set(detail.isDemoPreview);
      }
    });
  }

  protected insertSampleHandbook(): void {
    const sample = {
      schema: 'langlab.handbook.v1',
      durationMinutes: 10,
      goals: ['Опанувати ключові фрази теми', 'Закріпити вимову та інтерактивні приклади'],
      sections: [
        {
          id: 'intro-1',
          title: 'Основне правило',
          kind: 'theory',
          paragraphs: [
            'Коротке та зрозуміле пояснення граматичного правила українською мовою.',
          ],
          examples: [
            {
              target: '¡Hola! ¿Cómo estás hoy?',
              ipa: '/ˈola ˈkomo esˈtas oi̯/',
              translation: 'Привіт! Як ти сьогодні?',
              note: 'Неформальне вітання',
            },
          ],
        },
      ],
    };
    this.contentJson.set(JSON.stringify(sample, null, 2));
  }

  protected appendSection(): void {
    try {
      const raw = this.contentJson().trim();
      const obj = raw ? JSON.parse(raw) : { schema: 'langlab.handbook.v1', sections: [] };
      if (!Array.isArray(obj.sections)) obj.sections = [];
      const nextNum = obj.sections.length + 1;
      obj.sections.push({
        id: `section-${nextNum}`,
        title: `Розділ ${nextNum}`,
        kind: 'theory',
        paragraphs: ['Новий блок теорії...'],
      });
      this.contentJson.set(JSON.stringify(obj, null, 2));
    } catch {
      this.insertSampleHandbook();
    }
  }

  protected async saveBlocks(): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const updated = await firstValueFrom(
        this.cmsApi.saveLessonBlocks(this.lessonId(), {
          title: this.title(),
          summary: this.summary(),
          theoryText: null,
          examplesText: null,
          contentJson: this.contentJson().trim() || null,
          changeSummary: this.changeSummary().trim() || null,
          isDemoPreview: this.isDemoPreview(),
        }),
      );
      this.changeSummary.set('');
      this.feedbackTone.set('success');
      this.feedback.set('Зміни та нову ревізію уроку збережено.');
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(updated);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async restoreRevision(revisionId: string): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const restored = await firstValueFrom(this.cmsApi.restoreLessonRevision(this.lessonId(), revisionId));
      this.feedbackTone.set('success');
      this.feedback.set('Ревізію відновлено та створено нову аудиторську копію.');
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(restored);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async submitForReview(): Promise<void> {
    await this.runWorkflowAction(
      () => firstValueFrom(this.cmsApi.submitLessonForReview(this.lessonId())),
      'Урок відправлено на редакційне погодження (InReview).',
    );
  }

  protected async approveReview(): Promise<void> {
    await this.runWorkflowAction(
      () => firstValueFrom(this.cmsApi.approveLessonReview(this.lessonId(), 'Approved in CMS editor')),
      'Урок погоджено (Approved) та готовий до публікації.',
    );
  }

  protected async rejectReview(): Promise<void> {
    await this.runWorkflowAction(
      () => firstValueFrom(this.cmsApi.rejectLessonReview(this.lessonId(), 'Потрібне доопрацювання прикладів.')),
      'Урок повернуто на доопрацювання (Rejected).',
    );
  }

  protected async publishCms(): Promise<void> {
    await this.runWorkflowAction(
      () => firstValueFrom(this.cmsApi.publishLessonCms(this.lessonId())),
      'Урок опубліковано разом зі знімком ревізії!',
    );
  }

  private async runWorkflowAction(action: () => Promise<LessonCmsDetailDto>, successMsg: string): Promise<void> {
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const res = await action();
      this.feedbackTone.set('success');
      this.feedback.set(successMsg);
      this.detailResource.reload();
      this.revisionsResource.reload();
      this.saved.emit(res);
    } catch (err: unknown) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected reviewTone(status: string): 'success' | 'primary' | 'danger' | 'neutral' {
    if (status === 'Approved') return 'success';
    if (status === 'InReview') return 'primary';
    if (status === 'Rejected') return 'danger';
    return 'neutral';
  }

  private showError(err: unknown): void {
    const httpErr = err as { error?: { detail?: string; title?: string }; message?: string };
    this.feedbackTone.set('error');
    this.feedback.set(httpErr?.error?.detail ?? httpErr?.error?.title ?? httpErr?.message ?? 'Operation failed.');
  }
}
