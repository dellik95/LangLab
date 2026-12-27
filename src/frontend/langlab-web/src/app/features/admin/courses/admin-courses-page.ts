import { statusLabelKey, statusTone } from './course-status';
import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { CourseDetailsForm } from './course-details-form';
import { NgOptimizedImage } from '@angular/common';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { rxResource, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { ThemeImagePipe } from '../../../core/theme/theme-image.pipe';
import {
  PillOption,
  UiAlert,
  UiBadge,
  UiButton,
  UiConfirmDialog,
  UiDataTable,
  UiIcon,
  UiInput,
  UiModal,
  UiPageHeader,
  UiPillFilter,
  UiStatCard,
  type UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import { AdminTaxonomyTabComponent } from '../content-ops/admin-taxonomy-tab';
import { ContentExportTab } from '../content-ops/content-export-tab';
import { ContentImportTab } from '../content-ops/content-import-tab';
import { ContentOperationsApiService } from '../content-ops/content-operations-api.service';
import { type ContentOpsFeedbackEvent, ContentQaTab } from '../content-ops/content-qa-tab';
import {
  AdminCoursesApiService,
  AdminCourseSummaryDto,
  PublicationStatusValue,
} from './admin-courses-api.service';

const DEFAULT_PAGE_SIZE = 20;
const VALID_TABS = new Set(['catalog', 'qa', 'taxonomy', 'import', 'export']);

@Component({
  selector: 'll-admin-courses-page',
  imports: [
    AdminTaxonomyTabComponent,
    ContentExportTab,
    ContentImportTab,
    ContentQaTab,
    CourseDetailsForm,
    NgOptimizedImage,
    RouterLink,
    ThemeImagePipe,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiConfirmDialog,
    UiDataTable,
    UiIcon,
    UiInput,
    UiModal,
    UiPageHeader,
    UiPillFilter,
    UiStatCard,
    UiTabs,
  ],
  templateUrl: './admin-courses-page.html',
})
export class AdminCoursesPage {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly api = inject(AdminCoursesApiService);
  private readonly contentOpsApi = inject(ContentOperationsApiService);
  private readonly i18n = inject(I18nStore);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly searchText = signal('');
  protected readonly levelFilter = signal('');
  protected readonly statusFilter = signal('');
  protected readonly page = signal(1);
  protected readonly showCreateForm = signal(false);
  protected readonly pendingStatusChange = signal<{
    course: AdminCourseSummaryDto;
    targetStatus: PublicationStatusValue;
  } | null>(null);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly opsFeedback = signal<ContentOpsFeedbackEvent | null>(null);
  protected readonly pendingImportJson = signal('');

  private readonly params = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly activeTab = computed(() => {
    const raw = this.params().get('tab');
    return raw && VALID_TABS.has(raw) ? raw : 'catalog';
  });

  private readonly healthSummaryResource = rxResource({
    stream: () => this.contentOpsApi.getContentHealth('all'),
  });

  protected readonly openIssuesCount = computed(() =>
    this.healthSummaryResource.hasValue() ? this.healthSummaryResource.value().openIssueReports : 0,
  );

  protected readonly tabs = computed<readonly UiTabItem[]>(() => [
    { id: 'catalog', label: this.i18n.translate('admin.coursesTabCatalog'), iconName: 'book-open' },
    {
      id: 'qa',
      label: this.i18n.translate('controls.qa'),
      iconName: 'flag',
      badge: this.openIssuesCount() > 0 ? this.openIssuesCount() : null,
    },
    { id: 'taxonomy', label: this.i18n.translate('controls.taxonomy'), iconName: 'folder' },
    { id: 'import', label: this.i18n.translate('controls.import'), iconName: 'upload' },
    { id: 'export', label: this.i18n.translate('controls.export'), iconName: 'download' },
  ]);

  protected selectTab(tabId: string): void {
    if (!VALID_TABS.has(tabId)) return;
    this.opsFeedback.set(null);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { tab: tabId === 'catalog' ? null : tabId },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected onOpsFeedback(event: ContentOpsFeedbackEvent): void {
    this.opsFeedback.set(event);
    if (event.tone === 'success') {
      this.coursesResource.reload();
      this.healthSummaryResource.reload();
    }
  }

  protected sendExportToImport(json: string): void {
    this.pendingImportJson.set(json);
    this.selectTab('import');
  }

  protected readonly statusOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('common.all') },
    { value: 'Draft', label: this.i18n.translate('admin.statusDraft') },
    { value: 'Published', label: this.i18n.translate('admin.statusPublished') },
    { value: 'Archived', label: this.i18n.translate('admin.statusArchived') },
  ]);

  protected readonly levelFilterOptions = computed<readonly PillOption[]>(() => [
    { value: '', label: this.i18n.translate('catalog.allLevels') },
    ...this.languageStore.levelOptions(),
  ]);

  protected readonly coursesResource = resource({
    params: () => ({
      search: this.searchText().trim() || null,
      targetLanguage: null,
      levelCode: this.levelFilter() || null,
      status: (this.statusFilter() || null) as PublicationStatusValue | null,
      page: this.page(),
      pageSize: DEFAULT_PAGE_SIZE,
    }),
    loader: ({ params }) => firstValueFrom(this.api.queryCourses(params)),
  });

  protected readonly items = computed(() => this.coursesResource.value()?.items ?? []);
  protected readonly totalPages = computed(() => this.coursesResource.value()?.totalPages ?? 1);
  protected readonly totalCoursesCount = computed(() => this.coursesResource.value()?.totalCount ?? 0);
  protected readonly publishedCount = computed(() => this.items().filter((c) => c.status === 'Published').length);
  protected readonly draftCount = computed(() => this.items().filter((c) => c.status === 'Draft').length);
  protected readonly archivedCount = computed(() => this.items().filter((c) => c.status === 'Archived').length);

  protected onSearchChange(next: string): void {
    this.searchText.set(next);
    this.page.set(1);
  }

  protected onStatusChange(next: string): void {
    this.statusFilter.set(next);
    this.page.set(1);
  }

  protected onLevelFilterChange(next: string): void {
    this.levelFilter.set(next);
    this.page.set(1);
  }

  protected onPageChange(nextPage: number): void {
    this.page.set(nextPage);
  }

  protected openCreateForm(): void { this.showCreateForm.set(true); }
  protected closeForm(): void { this.showCreateForm.set(false); }

  protected readonly statusTone = statusTone;
  protected readonly statusLabelKey = statusLabelKey;

  protected promptStatusChange(
    course: AdminCourseSummaryDto,
    targetStatus: PublicationStatusValue,
  ): void {
    this.pendingStatusChange.set({ course, targetStatus });
  }

  protected async confirmStatusChange(): Promise<void> {
    const pending = this.pendingStatusChange();
    if (!pending || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      await firstValueFrom(
        this.api.changeStatus(pending.course.id, {
          targetStatus: pending.targetStatus,
          expectedVersion: pending.course.version,
        }),
      );
      this.pendingStatusChange.set(null);
      this.coursesResource.reload();
    } catch (error: unknown) {
      if (isApiError(error)) {
        this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
        this.traceId.set(error.traceId);
      } else {
        this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
      }
      this.pendingStatusChange.set(null);
    } finally {
      this.saving.set(false);
    }
  }
}
