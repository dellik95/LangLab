import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { extractApiError } from '../../../core/api/api-error.model';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TaxonomyApiService, type CourseTaxonomySummaryDto } from '../../../core/content/taxonomy-api.service';
import { ContentTranslationsApiService, TranslationFieldPairDto } from '../../../core/content/content-translations-api.service';
import { PendingRows } from '../pending-rows';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiModal,
  UiSelect,
  UiSelectOption,
  UiTextarea,
} from '../../../shared/ui';

@Component({
  selector: 'll-admin-taxonomy-tab',
  imports: [
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiField,
    UiIcon,
    UiInput,
    UiModal,
    UiSelect,
    UiTextarea,
  ],
  template: `
    <div class="space-y-6">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Categories & Tags Management -->
      <div class="grid gap-5 lg:grid-cols-2">
        <ll-card>
          <div class="space-y-4">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="folder" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.categoriesTitle' | t }} ({{ categories().length }})
              </h2>
              <ll-button size="sm" variant="primary" (clicked)="openCategoryModal()">
                <ll-icon name="plus" [size]="14" />
                {{ 'common.add' | t }}
              </ll-button>
            </div>

            <div class="flex flex-wrap gap-2">
              @for (cat of categories(); track cat.id) {
                <span class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] px-3 py-1.5 text-xs font-bold">
                  <span>{{ cat.name }}</span>
                  <ll-badge tone="neutral">{{ cat.courseCount }}</ll-badge>
                  <button type="button" (click)="deleteCategory(cat.id)" class="text-[var(--color-text-muted)] hover:text-[var(--color-danger)] cursor-pointer">
                    <ll-icon name="x" [size]="12" />
                  </button>
                </span>
              } @empty {
                <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
              }
            </div>
          </div>
        </ll-card>

        <ll-card>
          <div class="space-y-4">
            <div class="flex items-center justify-between gap-2">
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="sparkles" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.tagsTitle' | t }} ({{ tags().length }})
              </h2>
              <ll-button size="sm" variant="primary" (clicked)="openTagModal()">
                <ll-icon name="plus" [size]="14" />
                {{ 'common.add' | t }}
              </ll-button>
            </div>

            <div class="flex flex-wrap gap-2">
              @for (tag of tags(); track tag.id) {
                <span class="inline-flex items-center gap-1.5 rounded-xl border border-[var(--color-border)] bg-[var(--color-primary-soft)]/35 px-3 py-1.5 text-xs font-bold text-[var(--color-primary)]">
                  <span>#{{ tag.name }}</span>
                  <button type="button" (click)="deleteTag(tag.id)" class="text-[var(--color-text-muted)] hover:text-[var(--color-danger)] cursor-pointer">
                    <ll-icon name="x" [size]="12" />
                  </button>
                </span>
              } @empty {
                <p class="text-xs text-[var(--color-text-muted)]">{{ 'common.noResults' | t }}</p>
              }
            </div>
          </div>
        </ll-card>
      </div>

      <!-- Course Category & Tag Assignments -->
      <ll-card>
        <div class="space-y-4">
          <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
            <ll-icon name="layers" [size]="17" class="text-[var(--color-primary)]" />
            {{ 'm4.courseTaxonomyTitle' | t }}
          </h2>

          <div class="space-y-2.5">
            @for (course of taxonomyCourses(); track course.courseId) {
              <div class="rounded-2xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3.5 flex flex-wrap items-center justify-between gap-3">
                <div class="space-y-1 min-w-[200px]">
                  <div class="flex items-center gap-2">
                    <span class="text-sm font-extrabold text-[var(--color-text-primary)]">{{ course.title }}</span>
                    <ll-badge [tone]="course.status === 'Published' ? 'success' : 'neutral'">
                      {{ courseStatusKey(course.status) | t }}
                    </ll-badge>
                  </div>
                  <div class="flex flex-wrap items-center gap-1.5">
                    @for (t of course.tags; track t.id) {
                      <span class="inline-flex items-center gap-1 rounded-lg bg-[var(--color-primary-soft)] px-2 py-0.5 text-[11px] font-bold text-[var(--color-primary)]">
                        #{{ t.name }}
                        <button type="button" (click)="removeTagFromCourse(course.courseId, t.id)" class="hover:text-[var(--color-danger)] cursor-pointer">
                          <ll-icon name="x" [size]="10" />
                        </button>
                      </span>
                    }
                  </div>
                </div>

                <div class="flex flex-wrap items-center gap-2">
                  <div class="w-44">
                    <ll-select
                      size="sm"
                      [disabled]="pending.has('cat:' + course.courseId)"
                      [options]="categorySelectOptions()"
                      [value]="course.categoryId || ''"
                      (valueChange)="setCourseCategory(course.courseId, $event)"
                    />
                  </div>
                  @if (availableTagOptions(course).length > 1) {
                    <div class="w-40">
                      <ll-select
                        size="sm"
                        [disabled]="pending.has('tag:' + course.courseId)"
                        [options]="availableTagOptions(course)"
                        value=""
                        (valueChange)="attachTagToCourse(course.courseId, $event)"
                      />
                    </div>
                  }
                </div>
              </div>
            }
          </div>
        </div>
      </ll-card>

      <!-- Side-by-Side Localization List (Edit in Modal) -->
      <ll-card>
        <div class="space-y-4">
          <div class="flex flex-wrap items-center justify-between gap-3">
            <div>
              <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="globe" [size]="17" class="text-[var(--color-primary)]" />
                {{ 'm4.localizationTitle' | t }}
              </h2>
              <p class="text-xs text-[var(--color-text-secondary)]">
                {{ 'm4.localizationSubtitle' | t }}
              </p>
            </div>
            <div class="w-36">
              <ll-select size="sm" [options]="localeOptions()" [(value)]="targetLocale" />
            </div>
          </div>

          <div class="space-y-2.5 max-h-[420px] overflow-y-auto pr-1">
            @for (row of translations(); track row.entityType + row.entityId + row.field) {
              <div class="grid gap-3 md:grid-cols-12 items-center rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 text-xs">
                <div class="md:col-span-5 space-y-1">
                  <div class="flex items-center gap-1.5">
                    <ll-badge tone="neutral">{{ row.entityType }}.{{ row.field }}</ll-badge>
                    <ll-badge [tone]="row.usingFallback ? 'warning' : 'success'">
                      {{ row.usingFallback ? 'Fallback (' + row.baseLocale + ')' : row.targetLocale.toUpperCase() }}
                    </ll-badge>
                  </div>
                  <p class="text-[var(--color-text-primary)] font-medium">{{ row.baseValue }}</p>
                </div>

                <div class="md:col-span-5 text-[var(--color-text-secondary)] break-words">
                  {{ row.translatedValue || row.baseValue }}
                </div>

                <div class="md:col-span-2 flex justify-end">
                  <ll-button size="sm" variant="secondary" (clicked)="openTranslationModal(row)">
                    <ll-icon name="edit" [size]="13" />
                    {{ 'common.edit' | t }}
                  </ll-button>
                </div>
              </div>
            }
          </div>
        </div>
      </ll-card>

      <!-- Add Category Modal -->
      @if (categoryModalOpen()) {
        <ll-modal labelledBy="add-category-modal-title" [busy]="busy()" (dismissed)="categoryModalOpen.set(false)">
          <form class="space-y-4" (submit)="createCategory($event)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="add-category-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="folder" [size]="18" class="text-[var(--color-primary)]" />
                {{ 'm4.categoriesTitle' | t }}
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="busy()" (clicked)="categoryModalOpen.set(false)">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>
            <ll-field [label]="'m4.categoryNamePlaceholder' | t" fieldId="new-cat-name" [required]="true">
              <ll-input inputId="new-cat-name" [(value)]="newCategoryName" [placeholder]="'m4.categoryNamePlaceholder' | t" />
            </ll-field>
            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="busy()" (clicked)="categoryModalOpen.set(false)">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="busy()" [disabled]="!newCategoryName().trim()">
                <ll-icon name="plus" [size]="14" />
                {{ 'common.add' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <!-- Add Tag Modal -->
      @if (tagModalOpen()) {
        <ll-modal labelledBy="add-tag-modal-title" [busy]="busy()" (dismissed)="tagModalOpen.set(false)">
          <form class="space-y-4" (submit)="createTag($event)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="add-tag-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="sparkles" [size]="18" class="text-[var(--color-primary)]" />
                {{ 'm4.tagsTitle' | t }}
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="busy()" (clicked)="tagModalOpen.set(false)">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>
            <ll-field [label]="'m4.tagNamePlaceholder' | t" fieldId="new-tag-name" [required]="true">
              <ll-input inputId="new-tag-name" [(value)]="newTagName" [placeholder]="'m4.tagNamePlaceholder' | t" />
            </ll-field>
            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="busy()" (clicked)="tagModalOpen.set(false)">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="busy()" [disabled]="!newTagName().trim()">
                <ll-icon name="plus" [size]="14" />
                {{ 'common.add' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }

      <!-- Edit Localization Modal -->
      @if (editingTranslation(); as row) {
        <ll-modal labelledBy="edit-translation-modal-title" size="xl" [busy]="busy()" (dismissed)="editingTranslation.set(null)">
          <form class="space-y-4" (submit)="saveTranslation($event, row)" novalidate>
            <div class="flex items-center justify-between gap-2">
              <h2 id="edit-translation-modal-title" class="text-lg font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
                <ll-icon name="globe" [size]="18" class="text-[var(--color-primary)]" />
                {{ row.entityType }}.{{ row.field }} ({{ row.targetLocale.toUpperCase() }})
              </h2>
              <ll-button variant="ghost" size="sm" [disabled]="busy()" (clicked)="editingTranslation.set(null)">
                <ll-icon name="x" [size]="15" />
              </ll-button>
            </div>

            <div class="rounded-xl border border-[var(--color-border)] bg-[var(--color-surface-canvas)] p-3 text-xs space-y-1">
              <span class="font-bold uppercase text-[var(--color-text-secondary)]">{{ row.baseLocale }}</span>
              <p class="text-sm text-[var(--color-text-primary)]">{{ row.baseValue }}</p>
            </div>

            <ll-field [label]="row.targetLocale.toUpperCase()" fieldId="edit-loc-value">
              <ll-textarea inputId="edit-loc-value" [rows]="4" [(value)]="editingTranslationDraft" [placeholder]="row.baseValue" />
            </ll-field>

            <div class="flex justify-end gap-2 pt-2 border-t border-[var(--color-border)]">
              <ll-button variant="secondary" [disabled]="busy()" (clicked)="editingTranslation.set(null)">
                {{ 'common.cancel' | t }}
              </ll-button>
              <ll-button type="submit" variant="primary" [loading]="busy()">
                <ll-icon name="check" [size]="14" />
                {{ 'common.save' | t }}
              </ll-button>
            </div>
          </form>
        </ll-modal>
      }
    </div>
  `,
})
export class AdminTaxonomyTabComponent {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  private readonly taxonomyApi = inject(TaxonomyApiService);
  private readonly contentTranslationsApi = inject(ContentTranslationsApiService);

  protected readonly categoryModalOpen = signal(false);
  protected readonly tagModalOpen = signal(false);
  protected readonly newCategoryName = signal('');
  protected readonly newTagName = signal('');
  protected readonly targetLocale = signal('en');
  protected readonly editingTranslation = signal<TranslationFieldPairDto | null>(null);
  protected readonly editingTranslationDraft = signal('');
  protected readonly busy = signal(false);
  protected readonly pending = new PendingRows();
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');

  protected readonly localeOptions = computed(() => this.languageStore.instructionLocales().map(value => ({
    value, label: new Intl.DisplayNames([value], { type: 'language' }).of(value) ?? value,
  })));

  protected readonly categoriesRes = resource({ loader: () => firstValueFrom(this.taxonomyApi.listCategories()) });
  protected readonly tagsRes = resource({ loader: () => firstValueFrom(this.taxonomyApi.listTags()) });
  protected readonly coursesRes = resource({ loader: () => firstValueFrom(this.taxonomyApi.listTaxonomyCourses()) });
  protected readonly translationsRes = resource({
    params: () => this.targetLocale(),
    loader: ({ params }) => firstValueFrom(this.contentTranslationsApi.getTranslations(params)),
  });

  protected readonly categories = computed(() => this.categoriesRes.value() ?? []);
  protected readonly tags = computed(() => this.tagsRes.value() ?? []);
  protected readonly taxonomyCourses = computed(() => this.coursesRes.value() ?? []);
  protected readonly translations = computed(() => this.translationsRes.value() ?? []);

  protected readonly categorySelectOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('controls.uncategorized') },
    ...this.categories().map((c) => ({ value: c.id, label: c.name })),
  ]);

  protected availableTagOptions(course: CourseTaxonomySummaryDto): readonly UiSelectOption[] {
    const attached = new Set(course.tags.map((t) => t.id));
    return [
      { value: '', label: this.i18n.translate('controls.addTag') },
      ...this.tags()
        .filter((t) => !attached.has(t.id))
        .map((t) => ({ value: t.id, label: `#${t.name}` })),
    ];
  }

  protected courseStatusKey(status: string): string {
    if (status === 'Published') return 'admin.statusPublished';
    if (status === 'Archived') return 'admin.statusArchived';
    return 'admin.statusDraft';
  }

  protected openCategoryModal(): void {
    this.newCategoryName.set('');
    this.categoryModalOpen.set(true);
  }

  protected openTagModal(): void {
    this.newTagName.set('');
    this.tagModalOpen.set(true);
  }

  protected openTranslationModal(row: TranslationFieldPairDto): void {
    this.editingTranslation.set(row);
    this.editingTranslationDraft.set(row.translatedValue ?? '');
  }

  protected async createCategory(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.newCategoryName().trim() || this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.taxonomyApi.createCategory({ name: this.newCategoryName().trim() }));
      this.newCategoryName.set('');
      this.categoryModalOpen.set(false);
      this.categoriesRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.category'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteCategory(id: string): Promise<void> {
    if (!this.pending.start(`del-cat:${id}`)) return;
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.deleteCategory(id));
      this.categoriesRes.reload();
      this.coursesRes.reload();
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(`del-cat:${id}`);
    }
  }

  protected async createTag(event: Event): Promise<void> {
    event.preventDefault();
    if (!this.newTagName().trim() || this.busy()) return;
    this.busy.set(true);
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.createTag({ name: this.newTagName().trim() }));
      this.newTagName.set('');
      this.tagModalOpen.set(false);
      this.tagsRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.tag'));
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteTag(id: string): Promise<void> {
    if (!this.pending.start(`del-tag:${id}`)) return;
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.deleteTag(id));
      this.tagsRes.reload();
      this.coursesRes.reload();
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(`del-tag:${id}`);
    }
  }

  protected async setCourseCategory(courseId: string, catId: string): Promise<void> {
    if (!this.pending.start(`cat:${courseId}`)) return;
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.assignCourseCategory(courseId, catId || null));
      this.coursesRes.reload();
      this.categoriesRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.courseCategory'));
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(`cat:${courseId}`);
    }
  }

  protected async attachTagToCourse(courseId: string, tagId: string): Promise<void> {
    if (!tagId || !this.pending.start(`tag:${courseId}`)) return;
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.assignTag('Course', courseId, tagId));
      this.coursesRes.reload();
      this.tagsRes.reload();
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(`tag:${courseId}`);
    }
  }

  protected async removeTagFromCourse(courseId: string, tagId: string): Promise<void> {
    if (!this.pending.start(`rm-tag:${courseId}:${tagId}`)) return;
    this.feedback.set(null);
    try {
      await firstValueFrom(this.taxonomyApi.removeTagAssignment('Course', courseId, tagId));
      this.coursesRes.reload();
      this.tagsRes.reload();
    } catch (error: unknown) {
      this.feedbackTone.set('error');
      this.feedback.set(extractApiError(error, this.i18n.translate('common.errorGeneric')));
    } finally {
      this.pending.finish(`rm-tag:${courseId}:${tagId}`);
    }
  }

  protected async saveTranslation(event: Event, row: TranslationFieldPairDto): Promise<void> {
    event.preventDefault();
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(
        this.contentTranslationsApi.upsertTranslation({
          entityType: row.entityType,
          entityId: row.entityId,
          field: row.field,
          locale: row.targetLocale,
          value: this.editingTranslationDraft(),
        }),
      );
      this.editingTranslation.set(null);
      this.translationsRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.translation', { locale: row.targetLocale.toUpperCase() }));
    } finally {
      this.busy.set(false);
    }
  }
}
