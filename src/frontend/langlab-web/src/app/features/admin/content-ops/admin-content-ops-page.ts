import { PendingRows } from '../pending-rows';
import { rxResource } from '@angular/core/rxjs-interop';
import { ContentImportResultDto, ContentOperationsApiService } from './content-operations-api.service';
import { ContentIssueReportDto } from '../../../core/content/lesson-reports-api.service';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { extractApiError } from '../../../core/api/api-error.model';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiPageHeader,
  UiSelect,
  UiSelectOption,
  UiStatCard,
  UiTabItem,
  UiTabs,
  UiTextarea,
} from '../../../shared/ui';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { AdminTaxonomyTabComponent } from './admin-taxonomy-tab';

@Component({
  selector: 'll-admin-content-ops-page',
  imports: [
    AdminTaxonomyTabComponent,
    DatePipe,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiPageHeader,
    UiSelect,
    UiStatCard,
    UiTabs,
    UiTextarea,
  ],
  template: `
    <section class="space-y-6">
      <ll-page-header
        [title]="'admin.contentOpsTitle' | t"
        [subtitle]="'admin.contentOpsSubtitle' | t"
      >
        <ll-icon headerIcon name="folder" [size]="22" />
      </ll-page-header>

      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <ll-tabs [ariaLabel]="'nav.adminContentOps' | t" [items]="tabs()" [(activeId)]="activeTab">

      <!-- TAB 1: CONTENT QA & STUDENT REPORTS (#87 [H04]) -->
      @if (activeTab() === 'qa') {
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
              <div class="w-44">
                <ll-select size="sm" icon="filter" [options]="reportStatusOptions()" [(value)]="reportStatusFilter" />
              </div>
            </div>

            <div class="space-y-3">
              @for (rep of reports(); track rep.id) {
                <div class="rounded-xl border border-[var(--color-border)] p-3.5 space-y-2">
                  <div class="flex flex-wrap items-center justify-between gap-2">
                    <div class="flex flex-wrap items-center gap-2 text-xs">
                      <ll-badge tone="primary">{{ rep.category }}</ll-badge>
                      <span class="font-bold text-[var(--color-text-primary)]">{{ rep.lessonTitle }}</span>
                      <span class="text-[var(--color-text-secondary)]">({{ rep.courseTitle }})</span>
                    </div>
                    <ll-badge [tone]="rep.status === 'Open' ? 'danger' : rep.status === 'Resolved' ? 'success' : 'neutral'" [dot]="true">
                      {{ rep.status }}
                    </ll-badge>
                  </div>
                  <p class="text-sm text-[var(--color-text-primary)]">{{ rep.description }}</p>
                  <div class="flex flex-wrap items-center justify-between gap-2 pt-2 border-t border-[var(--color-border)]">
                    <span class="text-xs text-[var(--color-text-muted)]">{{ rep.createdAtUtc | date: 'short' : undefined : formatLocale() }}</span>
                    <div class="flex items-center gap-1.5">
                      <ll-button size="sm" variant="secondary" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'InProgress')">
                        {{ 'controls.inProgress' | t }}
                      </ll-button>
                      <ll-button size="sm" variant="primary" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'Resolved')">
                        {{ 'controls.resolved' | t }}
                      </ll-button>
                      <ll-button size="sm" variant="ghost" [disabled]="pending.has(rep.id)" (clicked)="updateReport(rep, 'Dismissed')">
                        {{ 'controls.dismissed' | t }}
                      </ll-button>
                    </div>
                  </div>
                </div>
              } @empty {
                <p class="py-6 text-center text-sm text-[var(--color-text-muted)]">
                  {{ 'common.noResults' | t }}
                </p>
              }
            </div>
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
      }

      <!-- TAB 2: WEB IMPORT WIZARD (#86 [H03]) -->
      @if (activeTab() === 'import') {
        <div class="grid gap-5 lg:grid-cols-12">
          <div class="lg:col-span-7">
            <ll-card>
              <div class="space-y-4">
                <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                  <ll-icon name="upload" [size]="17" class="text-[var(--color-primary)]" />
                  {{ 'admin.cmsImportWizardTitle' | t }}
                </h2>

                <ll-field [label]="'admin.cmsPackageJsonLabel' | t" fieldId="import-json">
                  <ll-textarea
                    inputId="import-json"
                    [rows]="14"
                    [monospace]="true"
                    [(value)]="importJson"
                    placeholder='{"schema":"langlab.course-package.v1","slug":"es-demo","targetLanguage":"es",...}'
                  />
                </ll-field>

                <div class="flex flex-wrap items-center gap-2">
                  <ll-button variant="secondary" [loading]="busy()" (clicked)="runImport(true)">
                    <ll-icon name="eye" [size]="15" />
                    {{ 'admin.cmsDryRunBtn' | t }}
                  </ll-button>
                  <ll-button variant="primary" [loading]="busy()" [disabled]="!importJson().trim()" (clicked)="runImport(false)">
                    <ll-icon name="check" [size]="15" />
                    {{ 'admin.cmsCommitImportBtn' | t }}
                  </ll-button>
                </div>
              </div>
            </ll-card>
          </div>

          <div class="lg:col-span-5 space-y-4">
            @if (importResult(); as res) {
              <ll-card>
                <div class="space-y-3">
                  <div class="flex items-center justify-between gap-2">
                    <h3 class="text-sm font-extrabold">
                      {{ res.dryRun ? 'Dry-Run Diff' : 'Import Committed' }} · {{ res.courseSlug }}
                    </h3>
                    <ll-badge [tone]="res.errors.length === 0 ? 'success' : 'danger'">{{ res.status }}</ll-badge>
                  </div>

                  <div class="grid grid-cols-2 gap-2 text-xs">
                    <div class="rounded-lg bg-[var(--color-surface-canvas)] p-2">
                      Modules: +{{ res.modulesToCreate }} / ~{{ res.modulesToUpdate }}
                    </div>
                    <div class="rounded-lg bg-[var(--color-surface-canvas)] p-2">
                      Lessons: +{{ res.lessonsToCreate }} / ~{{ res.lessonsToUpdate }}
                    </div>
                  </div>

                  @for (err of res.errors; track err) {
                    <p class="text-xs text-[var(--color-danger)] font-semibold">{{ err }}</p>
                  }

                  <div class="space-y-1.5 max-h-64 overflow-y-auto">
                    @for (d of res.diffItems; track $index) {
                      <div class="flex items-center justify-between gap-2 rounded-lg border border-[var(--color-border)] px-2.5 py-1.5 text-xs">
                        <span class="truncate"><strong>{{ d.entityType }}</strong> {{ d.key }} — {{ d.details }}</span>
                        <ll-badge [tone]="d.action === 'Create' ? 'success' : 'primary'">{{ d.action }}</ll-badge>
                      </div>
                    }
                  </div>
                </div>
              </ll-card>
            }

            <ll-card>
              <div class="space-y-2.5">
                <h3 class="text-sm font-extrabold text-[var(--color-text-primary)]">
                  {{ 'admin.cmsRecentImportsTitle' | t }}
                </h3>
                @for (job of importJobs(); track job.id) {
                  <div class="flex items-center justify-between gap-2 rounded-lg border border-[var(--color-border)] px-3 py-2 text-xs">
                    <div>
                      <span class="font-semibold uppercase">{{ job.targetLanguage }}</span>
                      <span class="mx-1 text-[var(--color-text-muted)]">·</span>
                      <span>{{ job.dryRun ? 'Dry-Run' : 'Commit' }}</span>
                    </div>
                    <div class="flex items-center gap-2">
                      <ll-badge [tone]="job.status === 'Failed' ? 'danger' : 'success'">{{ job.status }}</ll-badge>
                      <span class="text-[var(--color-text-muted)]">{{ job.createdAtUtc | date: 'shortTime' : undefined : formatLocale() }}</span>
                    </div>
                  </div>
                } @empty {
                  <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
                }
              </div>
            </ll-card>
          </div>
        </div>
      }

      <!-- TAB 3: EXPORT COURSE PACKAGE (#86 [H03]) -->
      @if (activeTab() === 'export') {
        <ll-card>
          <div class="space-y-4">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="download" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'admin.cmsExportTitle' | t }}
            </h2>

            <div class="flex flex-wrap items-end gap-3">
              <div class="w-full sm:w-80">
                <ll-field [label]="'nav.adminCourses' | t" fieldId="export-course">
                  <ll-select inputId="export-course" [options]="courseSelectOptions()" [(value)]="selectedExportCourseId" />
                </ll-field>
              </div>
              <ll-button variant="primary" [loading]="busy()" [disabled]="!selectedExportCourseId()" (clicked)="exportSelectedCourse()">
                <ll-icon name="download" [size]="15" />
                {{ 'admin.cmsExportJsonBtn' | t }}
              </ll-button>
              @if (exportedJson()) {
                <ll-button variant="secondary" (clicked)="sendExportToImport()">
                  <ll-icon name="swap" [size]="15" />
                  {{ 'admin.cmsLoadInImportBtn' | t }}
                </ll-button>
              }
            </div>

            @if (exportedJson()) {
              <pre class="max-h-96 overflow-auto rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 text-xs font-mono">{{ exportedJson() }}</pre>
            }
          </div>
        </ll-card>
      }
      <!-- TAB 4: CONTENT TAXONOMY & LOCALIZATION (#85 [H02]) -->
      @if (activeTab() === 'taxonomy') {
        @defer (on immediate) {
          <ll-admin-taxonomy-tab />
        } @placeholder {
          <div class="min-h-24" aria-busy="true"></div>
        } @error {
          <p role="alert">{{ 'common.errorGeneric' | t }}</p>
        }
      }
      </ll-tabs>
    </section>
  `,
})
export class AdminContentOpsPage {
  private readonly i18n = inject(I18nStore);
  protected readonly formatLocale = this.i18n.intlLocale;
  private readonly contentOperationsApi = inject(ContentOperationsApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);

  protected readonly activeTab = signal('qa');
  protected readonly reportStatusFilter = signal('all');
  protected readonly importJson = signal('');
  protected readonly importResult = signal<ContentImportResultDto | null>(null);
  protected readonly selectedExportCourseId = signal('');
  protected readonly exportedJson = signal('');
  protected readonly pending = new PendingRows();
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'qa', label: this.i18n.translate('controls.qa'), iconName: 'flag' },
    { id: 'taxonomy', label: this.i18n.translate('controls.taxonomy'), iconName: 'folder' },
    { id: 'import', label: this.i18n.translate('controls.import'), iconName: 'upload' },
    { id: 'export', label: this.i18n.translate('controls.export'), iconName: 'download' },
  ]);

  protected readonly reportStatusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'all', label: this.i18n.translate('controls.allStatus') },
    { value: 'Open', label: 'Open' },
    { value: 'InProgress', label: 'InProgress' },
    { value: 'Resolved', label: 'Resolved' },
    { value: 'Dismissed', label: 'Dismissed' },
  ]);

  private readonly healthResource = rxResource({
    params: () => this.activeTab() === 'qa' ? true : undefined,
    stream: () => this.contentOperationsApi.getContentHealth('all'),
  });

  private readonly reportsResource = rxResource({
    params: () => this.activeTab() === 'qa' ? this.reportStatusFilter() : undefined,
    stream: ({ params }) => this.contentOperationsApi.queryContentReports({ status: params }),
  });

  private readonly jobsResource = rxResource({
    params: () => this.activeTab() === 'import' ? true : undefined,
    stream: () => this.contentOperationsApi.listImportJobs(15),
  });

  private readonly coursesResource = rxResource({
    params: () => this.activeTab() === 'export' ? true : undefined,
    stream: () => this.coursesApi.queryCourses({
      search: null,
      targetLanguage: null,
      levelCode: null,
      status: null,
      page: 1,
      pageSize: 50,
    }),
  });

  protected readonly health = computed(() => this.healthResource.hasValue() ? this.healthResource.value() : null);
  protected readonly reports = computed(() => this.reportsResource.hasValue() ? this.reportsResource.value().items : []);
  protected readonly importJobs = computed(() => this.jobsResource.hasValue() ? this.jobsResource.value() : []);
  protected readonly courseSelectOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value().items : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: `${c.targetLanguage.toUpperCase()} ${c.levelCode}`,
    })),
  );

  protected async updateReport(rep: ContentIssueReportDto, status: string): Promise<void> {
    if (!this.pending.start(rep.id)) return;
    try {
      await firstValueFrom(this.contentOperationsApi.updateContentReportStatus(rep.id, status, null));
      this.reportsResource.reload();
    } catch (error) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(rep.id);
    }
  }

  protected async runImport(dryRun: boolean): Promise<void> {
    const payload = this.importJson().trim();
    if (this.busy() || !payload || (!dryRun && !confirm(this.i18n.translate('editor.importWarning')))) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      const res = await firstValueFrom(this.contentOperationsApi.importCoursePackage(payload, dryRun));
      if (this.importJson().trim() !== payload) return;
      this.importResult.set(res);
      this.jobsResource.reload();
      this.feedbackTone.set(res.errors.length === 0 ? 'success' : 'error');
      this.feedback.set(
        dryRun
          ? this.i18n.translate('notices.dry', { modules: res.modulesToCreate, updatedModules: res.modulesToUpdate, lessons: res.lessonsToCreate, updatedLessons: res.lessonsToUpdate })
          : this.i18n.translate('notices.imported', { course: res.courseSlug }),
      );
    } catch (err: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(err, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.busy.set(false);
    }
  }

  protected async exportSelectedCourse(): Promise<void> {
    const id = this.selectedExportCourseId();
    if (!id || this.busy()) return;
    this.busy.set(true);
    try {
      const pkg = await firstValueFrom(this.contentOperationsApi.exportCourse(id));
      this.exportedJson.set(JSON.stringify(pkg, null, 2));
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.exported'));
    } catch (error) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.busy.set(false);
    }
  }

  protected sendExportToImport(): void {
    this.importJson.set(this.exportedJson());
    this.activeTab.set('import');
  }
}
