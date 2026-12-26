import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiTextarea,
} from '../../../shared/ui';
import { ContentImportResultDto, ContentOperationsApiService } from './content-operations-api.service';
import { type ContentOpsFeedbackEvent } from './content-qa-tab';

@Component({
  selector: 'll-content-import-tab',
  imports: [
    DatePipe,
    TranslatePipe,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiTextarea,
  ],
  template: `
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
              <ll-button variant="secondary" [loading]="busy()" [disabled]="!importJson().trim()" (clicked)="runImport(true)">
                <ll-icon name="eye" [size]="15" />
                {{ 'admin.cmsDryRunBtn' | t }}
              </ll-button>
              <ll-button variant="primary" [loading]="busy()" [disabled]="!importJson().trim()" (clicked)="requestCommitConfirm()">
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

    <ll-confirm-dialog
      [open]="confirmCommitOpen()"
      [title]="'admin.cmsCommitImportBtn' | t"
      [message]="'editor.importWarning' | t"
      [confirmLabel]="'admin.cmsCommitImportBtn' | t"
      [destructive]="true"
      [loading]="busy()"
      (confirmed)="confirmCommit()"
      (cancelled)="confirmCommitOpen.set(false)"
    />
  `,
})
export class ContentImportTab {
  private readonly i18n = inject(I18nStore);
  private readonly contentOperationsApi = inject(ContentOperationsApiService);

  readonly initialJson = input('');
  readonly feedback = output<ContentOpsFeedbackEvent>();

  protected readonly formatLocale = this.i18n.intlLocale;
  protected readonly importJson = linkedSignal(() => this.initialJson());
  protected readonly importResult = signal<ContentImportResultDto | null>(null);
  protected readonly busy = signal(false);
  protected readonly confirmCommitOpen = signal(false);

  private readonly jobsResource = rxResource({
    stream: () => this.contentOperationsApi.listImportJobs(15),
  });

  protected readonly importJobs = computed(() => (this.jobsResource.hasValue() ? this.jobsResource.value() : []));

  protected requestCommitConfirm(): void {
    if (this.busy() || !this.importJson().trim()) return;
    this.confirmCommitOpen.set(true);
  }

  protected async confirmCommit(): Promise<void> {
    this.confirmCommitOpen.set(false);
    await this.runImport(false);
  }

  protected async runImport(dryRun: boolean): Promise<void> {
    const payload = this.importJson().trim();
    if (this.busy() || !payload) return;
    this.busy.set(true);
    try {
      const res = await firstValueFrom(this.contentOperationsApi.importCoursePackage(payload, dryRun));
      if (this.importJson().trim() !== payload) return;
      this.importResult.set(res);
      this.jobsResource.reload();
      this.feedback.emit({
        tone: res.errors.length === 0 ? 'success' : 'error',
        message: dryRun
          ? this.i18n.translate('notices.dry', {
              modules: res.modulesToCreate,
              updatedModules: res.modulesToUpdate,
              lessons: res.lessonsToCreate,
              updatedLessons: res.lessonsToUpdate,
            })
          : this.i18n.translate('notices.imported', { course: res.courseSlug }),
      });
    } catch (err: unknown) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(err, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.busy.set(false);
    }
  }
}
