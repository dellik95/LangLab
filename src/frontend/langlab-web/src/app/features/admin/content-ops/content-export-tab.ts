import { Component, computed, inject, output, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiSelect,
  type UiSelectOption,
} from '../../../shared/ui';
import { AdminCoursesApiService } from '../courses/admin-courses-api.service';
import { ContentOperationsApiService } from './content-operations-api.service';
import { type ContentOpsFeedbackEvent } from './content-qa-tab';

@Component({
  selector: 'll-content-export-tab',
  imports: [
    TranslatePipe,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiSelect,
  ],
  template: `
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
            <ll-button variant="secondary" (clicked)="copyExportedJson()">
              <ll-icon name="copy" [size]="15" />
              {{ 'ai.copyBtn' | t }}
            </ll-button>
            <ll-button variant="secondary" (clicked)="loadInImport.emit(exportedJson())">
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
  `,
})
export class ContentExportTab {
  private readonly i18n = inject(I18nStore);
  private readonly contentOperationsApi = inject(ContentOperationsApiService);
  private readonly coursesApi = inject(AdminCoursesApiService);

  readonly loadInImport = output<string>();
  readonly feedback = output<ContentOpsFeedbackEvent>();

  protected readonly selectedExportCourseId = signal('');
  protected readonly exportedJson = signal('');
  protected readonly busy = signal(false);

  private readonly coursesResource = rxResource({
    stream: () =>
      this.coursesApi.queryCourses({
        search: null,
        targetLanguage: null,
        levelCode: null,
        status: null,
        page: 1,
        pageSize: 50,
      }),
  });

  protected readonly courseSelectOptions = computed<readonly UiSelectOption[]>(() =>
    (this.coursesResource.hasValue() ? this.coursesResource.value().items : []).map((c) => ({
      value: c.id,
      label: c.title,
      badge: `${c.targetLanguage.toUpperCase()} ${c.levelCode}`,
    })),
  );

  protected async exportSelectedCourse(): Promise<void> {
    const id = this.selectedExportCourseId();
    if (!id || this.busy()) return;
    this.busy.set(true);
    try {
      const pkg = await firstValueFrom(this.contentOperationsApi.exportCourse(id));
      this.exportedJson.set(JSON.stringify(pkg, null, 2));
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('notices.exported'),
      });
    } catch (error) {
      this.feedback.emit({
        tone: 'error',
        message: extractApiError(error, this.i18n.translate('common.errorGeneric')),
      });
    } finally {
      this.busy.set(false);
    }
  }

  protected async copyExportedJson(): Promise<void> {
    const text = this.exportedJson();
    if (!text) return;
    try {
      await navigator.clipboard.writeText(text);
      this.feedback.emit({
        tone: 'success',
        message: this.i18n.translate('ai.copied'),
      });
    } catch {
      this.feedback.emit({
        tone: 'error',
        message: this.i18n.translate('common.errorGeneric'),
      });
    }
  }
}
