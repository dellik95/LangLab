import { DatePipe } from '@angular/common';
import { Component, computed, inject, output, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import {
  type ContentIssueAttachmentDto,
  type ContentIssueReportDto,
  LessonReportsApiService,
} from '../../../core/content/lesson-reports-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiModal,
  UiRichText,
  UiRichTextEditor,
  UiScreenshotGallery,
  UiScreenshotUploader,
  UiSelect,
  type UiSelectOption,
  UiStatCard,
  UiStateBox,
} from '../../../shared/ui';
import { richTextToPlainText } from '../../../shared/ui/rich-text/rich-text.utils';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { PendingRows } from '../pending-rows';
import { ContentOperationsApiService } from './content-operations-api.service';

export interface ContentOpsFeedbackEvent {
  readonly tone: 'success' | 'error' | 'info';
  readonly message: string;
}

@Component({
  selector: 'll-content-qa-tab',
  imports: [
    DatePipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiModal,
    UiRichText,
    UiRichTextEditor,
    UiScreenshotGallery,
    UiScreenshotUploader,
    UiSelect,
    UiStatCard,
    UiStateBox,
  ],
  template: `
    <div class="space-y-6">
      @if (health(); as h) {
        <div class="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <ll-stat-card [value]="h.totalLessons" [label]="'admin.lessonsTitle' | t" tone="primary">
            <ll-icon statIcon name="book-open" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.lessonsWithHandbookBlocks" [label]="'admin.cmsWithBlocksKpi' | t" tone="success">
            <ll-icon statIcon name="layers" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.inReviewLessons" [label]="'admin.cmsInReviewKpi' | t" tone="sky">
            <ll-icon statIcon name="eye" [size]="20" />
          </ll-stat-card>
          <ll-stat-card [value]="h.openIssueReports" [label]="'admin.cmsOpenReportsKpi' | t" tone="warm">
            <ll-icon statIcon name="flag" [size]="20" />
          </ll-stat-card>
        </div>
      }

      <ll-card>
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="flag" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.cmsStudentReportsTitle' | t }}
            </h2>
            <div class="flex flex-wrap items-center gap-2">
              <div class="w-44">
                <ll-select
                  size="sm"
                  icon="filter"
                  [options]="reportStatusOptions()"
                  [(value)]="reportStatusFilter"
                />
              </div>
              <ll-button size="sm" variant="primary" (clicked)="openPublishModal()">
                <ll-icon name="plus" [size]="14" />
                {{ 'admin.cmsPublishIssueBtn' | t }}
              </ll-button>
            </div>
          </div>

          @if (reportsResource.isLoading() && reports().length === 0) {
            <ll-state-box kind="loading" [title]="'common.loading' | t" />
          } @else if (reportsResource.error()) {
            <ll-alert tone="error" [message]="'common.errorGeneric' | t" />
          } @else {
            <div class="space-y-3">
              @for (rep of reports(); track rep.id) {
                <div class="rounded-xl border border-[var(--color-border)] p-4 space-y-3">
                  <div class="flex flex-wrap items-center justify-between gap-2">
                    <div class="flex flex-wrap items-center gap-2 text-xs">
                      <ll-badge tone="primary">{{ categoryLabel(rep.category) }}</ll-badge>
                      <span class="font-bold text-[var(--color-text-primary)]">{{ rep.lessonTitle }}</span>
                      <span class="text-[var(--color-text-secondary)]">({{ rep.courseTitle }})</span>
                    </div>
                    <ll-badge
                      [tone]="rep.status === 'Open' ? 'danger' : rep.status === 'Resolved' ? 'success' : rep.status === 'InProgress' ? 'warning' : 'neutral'"
                      [dot]="true"
                    >
                      {{ statusLabel(rep.status) }}
                    </ll-badge>
                  </div>

                  <ll-rich-text [content]="rep.description" class="text-sm text-[var(--color-text-primary)]" />

                  @if ((rep.attachments?.length ?? 0) > 0) {
                    <ll-screenshot-gallery [items]="rep.attachments!" />
                  }

                  <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                    <span class="text-xs text-[var(--color-text-muted)]">
                      {{ rep.createdAtUtc | date: 'short' : undefined : formatLocale() }}
                    </span>
                    <div class="flex flex-wrap items-center gap-1.5">
                      <ll-button
                        size="sm"
                        variant="secondary"
                        [disabled]="pending.has(rep.id) || rep.status === 'InProgress'"
                        (clicked)="updateReport(rep, 'InProgress')"
                      >
                        {{ 'controls.inProgress' | t }}
                      </ll-button>
                      <ll-button
                        size="sm"
                        variant="primary"
                        [disabled]="pending.has(rep.id) || rep.status === 'Resolved'"
                        (clicked)="updateReport(rep, 'Resolved')"
                      >
                        {{ 'controls.resolved' | t }}
                      </ll-button>
                      <ll-button
                        size="sm"
                        variant="ghost"
                        [disabled]="pending.has(rep.id) || rep.status === 'Dismissed'"
                        (clicked)="updateReport(rep, 'Dismissed')"
                      >
                        {{ 'controls.dismissed' | t }}
                      </ll-button>
                    </div>
                  </div>
                </div>
              } @empty {
                <ll-state-box kind="empty" [title]="'common.noResults' | t" />
              }
            </div>
          }
        </div>
      </ll-card>

      @if ((health()?.attentionItems?.length ?? 0) > 0) {
        <ll-card>
          <div class="space-y-3">
            <h3 class="text-sm font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="alert-triangle" [size]="16" class="text-[var(--color-warning)]" />
              {{ 'admin.cmsAttentionLessonsTitle' | t }}
            </h3>
            <div class="space-y-2">
              @for (item of health()!.attentionItems; track item.lessonId) {
                <div class="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--color-border)] px-3 py-2 text-xs">
                  <div>
                    <a [routerLink]="['/admin/courses', item.courseId]" class="font-bold text-[var(--color-primary)] hover:underline">
                      {{ item.courseTitle }}
                    </a>
                    <span class="mx-1.5 text-[var(--color-text-muted)]">/</span>
                    <span class="font-semibold">{{ item.lessonTitle }}</span>
                  </div>
                  <div class="flex items-center gap-1.5">
                    @for (miss of item.missingFields; track miss) {
                      <ll-badge tone="warning">missing: {{ miss }}</ll-badge>
                    }
                  </div>
                </div>
              }
            </div>
          </div>
        </ll-card>
      }

      <!-- Publish Formatted Issue with Screenshots Modal -->
      @if (publishModalOpen()) {
        <ll-modal
          labelledBy="publish-qa-issue-title"
          size="2xl"
          [busy]="publishing() || uploadingScreenshot()"
          (dismissed)="closePublishModal()"
        >
          <form (submit)="submitIssue($event)" class="space-y-4" novalidate>
            <div class="flex items-start justify-between gap-2">
              <div class="space-y-0.5">
                <h2
                  id="publish-qa-issue-title"
                  class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2"
                >
                  <ll-icon name="flag" [size]="18" class="text-[var(--color-primary)]" />
                  {{ 'admin.cmsPublishIssueTitle' | t }}
                </h2>
                <p class="text-xs text-[var(--color-text-secondary)]">
                  {{ 'admin.cmsPublishIssueHint' | t }}
                </p>
              </div>
              <ll-button
                variant="ghost"
                size="sm"
                [disabled]="publishing() || uploadingScreenshot()"
                (clicked)="closePublishModal()"
              >
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>

            @if (modalError(); as err) {
              <ll-alert tone="error" [message]="err" />
            }

            <div class="grid gap-3 sm:grid-cols-3">
              <ll-field [label]="'controls.course' | t" fieldId="qa-issue-course">
                <ll-select
                  inputId="qa-issue-course"
                  [options]="courseOptions()"
                  [value]="selectedCourseId()"
                  [disabled]="coursesResource.isLoading()"
                  [placeholder]="'admin.selectCoursePlaceholder' | t"
                  (valueChange)="onCourseChange($event)"
                />
              </ll-field>

              <ll-field [label]="'admin.cmsSelectLessonLabel' | t" fieldId="qa-issue-lesson">
                <ll-select
                  inputId="qa-issue-lesson"
                  [options]="lessonOptions()"
                  [(value)]="selectedLessonId"
                  [disabled]="!selectedCourseId() || courseDetailResource.isLoading()"
                  [placeholder]="'admin.cmsSelectLessonPlaceholder' | t"
                />
              </ll-field>

              <ll-field [label]="'lesson.reportCategoryLabel' | t" fieldId="qa-issue-category">
                <ll-select
                  inputId="qa-issue-category"
                  [options]="issueCategoryOptions()"
                  [(value)]="newCategory"
                />
              </ll-field>
            </div>

            <ll-field
              [label]="'lesson.reportDescLabel' | t"
              [hint]="'richText.pasteScreenshotHint' | t"
              fieldId="qa-issue-desc"
            >
              <ll-rich-text-editor
                [value]="newDescription()"
                [placeholder]="'lesson.reportDescPlaceholder' | t"
                [ariaLabel]="'lesson.reportDescLabel' | t"
                (valueChange)="newDescription.set($event)"
                (imagePasted)="onPastedImage($event)"
              />
            </ll-field>

            <ll-screenshot-uploader
              [items]="newAttachments()"
              [uploading]="uploadingScreenshot()"
              [disabled]="!selectedLessonId() || publishing()"
              (filesPicked)="uploadScreenshots($event)"
              (removed)="removeAttachment($event)"
            />

            @if (!selectedLessonId()) {
              <p class="text-[11px] text-[var(--color-text-muted)]">
                {{ 'admin.cmsSelectLessonBeforeUploadHint' | t }}
              </p>
            }

            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button
                variant="secondary"
                [disabled]="publishing() || uploadingScreenshot()"
                (clicked)="closePublishModal()"
              >
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button
                type="submit"
                variant="primary"
                [loading]="publishing()"
                [disabled]="!canPublish()"
              >
                {{ 'lesson.reportSubmitBtn' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }
    </div>
  `,
})
export class ContentQaTab {
  private readonly i18n = inject(I18nStore);
  private readonly contentOperationsApi = inject(ContentOperationsApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);
  private readonly lessonReportsApi = inject(LessonReportsApiService);
  private readonly uploader = viewChild(UiScreenshotUploader);

  readonly feedback = output<ContentOpsFeedbackEvent>();

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly reportStatusFilter = signal('all');
  protected readonly pending = new PendingRows();

  protected readonly publishModalOpen = signal(false);
  protected readonly selectedCourseId = signal('');
  protected readonly selectedLessonId = signal('');
  protected readonly newCategory = signal('Typo');
  protected readonly newDescription = signal('');
  protected readonly newAttachments = signal<readonly ContentIssueAttachmentDto[]>([]);
  protected readonly uploadingScreenshot = signal(false);
  protected readonly publishing = signal(false);
  protected readonly modalError = signal<string | null>(null);

  protected readonly reportStatusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Open', label: this.i18n.translate('admin.issueStatusOpen') },
    { value: 'InProgress', label: this.i18n.translate('controls.inProgress') },
    { value: 'Resolved', label: this.i18n.translate('controls.resolved') },
    { value: 'Dismissed', label: this.i18n.translate('controls.dismissed') },
  ]);

  protected readonly issueCategoryOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'Typo', label: this.i18n.translate('controls.typo') },
    { value: 'Translation', label: this.i18n.translate('controls.translation') },
    { value: 'Audio', label: this.i18n.translate('controls.audio') },
    { value: 'Exercise', label: this.i18n.translate('controls.exercise') },
  ]);

  protected readonly coursesResource = rxResource({
    params: () => (this.publishModalOpen() ? true : undefined),
    stream: () =>
      this.coursesApi.queryCourses({
        search: null,
        targetLanguage: null,
        levelCode: null,
        status: null,
        page: 1,
        pageSize: 100,
      }),
  });

  protected readonly courseDetailResource = rxResource({
    params: () => (this.publishModalOpen() && this.selectedCourseId() ? this.selectedCourseId() : undefined),
    stream: ({ params }) => this.coursesApi.getCourse(params),
  });

  protected readonly courseOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value().items : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: `${c.targetLanguage.toUpperCase()} ${c.levelCode}`,
    })),
  );

  protected readonly lessonOptions = computed<readonly UiSelectOption[]>(() => {
    const detail = this.courseDetailResource.hasValue() ? this.courseDetailResource.value() : null;
    if (!detail) return [];
    return detail.modules.flatMap((mod) =>
      mod.lessons.map((l) => ({
        value: l.id,
        label: l.title,
        description: mod.title,
      })),
    );
  });

  protected readonly canPublish = computed(
    () =>
      !this.publishing() &&
      !this.uploadingScreenshot() &&
      !!this.selectedLessonId() &&
      richTextToPlainText(this.newDescription()).length >= 5,
  );

  private readonly healthResource = rxResource({
    stream: () => this.contentOperationsApi.getContentHealth('all'),
  });

  protected readonly reportsResource = rxResource({
    params: () => this.reportStatusFilter(),
    stream: ({ params }) => this.contentOperationsApi.queryContentReports({ status: params }),
  });

  protected readonly health = computed(() =>
    this.healthResource.hasValue() ? this.healthResource.value() : null,
  );
  protected readonly reports = computed(() =>
    this.reportsResource.hasValue() ? this.reportsResource.value().items : [],
  );

  protected openPublishModal(): void {
    this.modalError.set(null);
    this.selectedCourseId.set('');
    this.selectedLessonId.set('');
    this.newCategory.set('Typo');
    this.newDescription.set('');
    this.newAttachments.set([]);
    this.publishModalOpen.set(true);
  }

  protected closePublishModal(): void {
    if (this.publishing() || this.uploadingScreenshot()) return;
    this.publishModalOpen.set(false);
  }

  protected onCourseChange(courseId: string): void {
    this.selectedCourseId.set(courseId);
    this.selectedLessonId.set('');
    this.newAttachments.set([]);
  }

  protected onPastedImage(file: File): void {
    if (!this.selectedLessonId()) {
      this.modalError.set(this.i18n.translate('admin.cmsSelectLessonBeforeUploadHint'));
      return;
    }
    this.uploader()?.validateAndEmit([file]);
  }

  protected async uploadScreenshots(files: readonly File[]): Promise<void> {
    const lessonId = this.selectedLessonId();
    if (!lessonId || files.length === 0 || this.uploadingScreenshot()) return;

    this.uploadingScreenshot.set(true);
    this.modalError.set(null);
    try {
      for (const file of files) {
        const uploaded = await firstValueFrom(
          this.lessonReportsApi.uploadIssueScreenshot(lessonId, file),
        );
        this.newAttachments.update((list) => [...list, uploaded]);
      }
    } catch (error: unknown) {
      this.modalError.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.uploadingScreenshot.set(false);
    }
  }

  protected removeAttachment(mediaId: string): void {
    this.newAttachments.update((list) => list.filter((item) => item.mediaId !== mediaId));
  }

  protected async submitIssue(event: Event): Promise<void> {
    event.preventDefault();
    const lessonId = this.selectedLessonId();
    if (!lessonId || !this.canPublish()) return;

    this.publishing.set(true);
    this.modalError.set(null);
    try {
      await firstValueFrom(
        this.lessonReportsApi.reportStudentLessonIssue(
          lessonId,
          this.newCategory(),
          this.newDescription().trim(),
          this.newAttachments().map((a) => a.mediaId),
        ),
      );
      this.publishModalOpen.set(false);
      this.reportsResource.reload();
      this.healthResource.reload();
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('notices.reported'),
      });
    } catch (error: unknown) {
      this.modalError.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.publishing.set(false);
    }
  }

  protected statusLabel(status: string): string {
    if (status === 'Open') return this.i18n.translate('admin.issueStatusOpen');
    if (status === 'InProgress') return this.i18n.translate('controls.inProgress');
    if (status === 'Resolved') return this.i18n.translate('controls.resolved');
    if (status === 'Dismissed') return this.i18n.translate('controls.dismissed');
    return status;
  }

  protected categoryLabel(category: string): string {
    if (category === 'Typo') return this.i18n.translate('controls.typo');
    if (category === 'Translation') return this.i18n.translate('controls.translation');
    if (category === 'Audio') return this.i18n.translate('controls.audio');
    if (category === 'Exercise') return this.i18n.translate('controls.exercise');
    return category;
  }

  protected async updateReport(rep: ContentIssueReportDto, status: string): Promise<void> {
    if (!this.pending.start(rep.id)) return;
    try {
      await firstValueFrom(this.contentOperationsApi.updateContentReportStatus(rep.id, status, null));
      this.reportsResource.reload();
      this.healthResource.reload();
    } catch (error) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(error, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.pending.finish(rep.id);
    }
  }
}
