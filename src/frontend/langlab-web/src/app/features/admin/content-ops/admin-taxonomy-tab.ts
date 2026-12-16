import { LanguageRegistryStore } from '../../../core/languages/language-registry.store';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import { TaxonomyApiService } from '../../../core/content/taxonomy-api.service';
import { ContentTranslationsApiService, TranslationFieldPairDto } from '../../../core/content/content-translations-api.service';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
} from '../../../shared/ui';

@Component({
  selector: 'll-admin-taxonomy-tab',
  imports: [TranslatePipe, UiAlert, UiBadge, UiButton, UiCard, UiIcon, UiInput, UiSelect],
  template: `
    <div class="space-y-6">
      @if (feedback(); as fb) {
        <ll-alert [tone]="feedbackTone()" [message]="fb" />
      }

      <!-- Categories & Tags Management -->
      <div class="grid gap-5 lg:grid-cols-2">
        <ll-card>
          <div class="space-y-4">
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="folder" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.categoriesTitle' | t }} ({{ categories().length }})
            </h2>

            <div class="flex items-center gap-2">
              <ll-input size="sm" [(value)]="newCategoryName" [placeholder]="'m4.categoryNamePlaceholder' | t" />
              <ll-button size="sm" variant="primary" [loading]="busy()" [disabled]="!newCategoryName().trim()" (clicked)="createCategory()">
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
            <h2 class="text-base font-extrabold text-[var(--color-text-primary)] flex items-center gap-2">
              <ll-icon name="sparkles" [size]="17" class="text-[var(--color-primary)]" />
              {{ 'm4.tagsTitle' | t }} ({{ tags().length }})
            </h2>

            <div class="flex items-center gap-2">
              <ll-input size="sm" [(value)]="newTagName" [placeholder]="'m4.tagNamePlaceholder' | t" />
              <ll-button size="sm" variant="primary" [loading]="busy()" [disabled]="!newTagName().trim()" (clicked)="createTag()">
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
                    <ll-badge [tone]="course.status === 'Published' ? 'success' : 'neutral'">{{ course.status }}</ll-badge>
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
                      [options]="categorySelectOptions()"
                      [value]="course.categoryId || ''"
                      (valueChange)="setCourseCategory(course.courseId, $event)"
                    />
                  </div>
                  @if (tags().length > 0) {
                    <div class="w-40">
                      <ll-select
                        size="sm"
                        [options]="tagSelectOptions()"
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

      <!-- Side-by-Side Localization Editor (#85 [H02]) -->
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

                <div class="md:col-span-5">
                  <ll-input
                    size="sm"
                    [value]="draftValue(row)"
                    (valueChange)="setDraftValue(row, $event)"
                    [placeholder]="row.baseValue"
                  />
                </div>

                <div class="md:col-span-2 flex justify-end">
                  <ll-button size="sm" variant="secondary" (clicked)="saveTranslation(row)">
                    <ll-icon name="check" [size]="13" />
                    {{ 'common.save' | t }}
                  </ll-button>
                </div>
              </div>
            }
          </div>
        </div>
      </ll-card>
    </div>
  `,
})
export class AdminTaxonomyTabComponent {
  private readonly languageStore = inject(LanguageRegistryStore);
  private readonly i18n = inject(I18nStore);
  private readonly taxonomyApi = inject(TaxonomyApiService);
  private readonly contentTranslationsApi = inject(ContentTranslationsApiService);

  protected readonly newCategoryName = signal('');
  protected readonly newTagName = signal('');
  protected readonly targetLocale = signal('en');
  protected readonly busy = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly feedbackTone = signal<'success' | 'error' | 'info'>('info');
  private readonly drafts = signal<Record<string, string>>({});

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

  protected readonly tagSelectOptions = computed<readonly UiSelectOption[]>(() => [
    { value: '', label: this.i18n.translate('controls.addTag') },
    ...this.tags().map((t) => ({ value: t.id, label: `#${t.name}` })),
  ]);

  protected draftKey(row: TranslationFieldPairDto): string {
    return `${row.entityType}:${row.entityId}:${row.field}:${row.targetLocale}`;
  }

  protected draftValue(row: TranslationFieldPairDto): string {
    const key = this.draftKey(row);
    return key in this.drafts() ? this.drafts()[key] : row.translatedValue;
  }

  protected setDraftValue(row: TranslationFieldPairDto, val: string): void {
    const key = this.draftKey(row);
    this.drafts.update((d) => ({ ...d, [key]: val }));
  }

  protected async createCategory(): Promise<void> {
    if (!this.newCategoryName().trim()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.taxonomyApi.createCategory({ name: this.newCategoryName().trim() }));
      this.newCategoryName.set('');
      this.categoriesRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.category'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteCategory(id: string): Promise<void> {
    await firstValueFrom(this.taxonomyApi.deleteCategory(id));
    this.categoriesRes.reload();
    this.coursesRes.reload();
  }

  protected async createTag(): Promise<void> {
    if (!this.newTagName().trim()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.taxonomyApi.createTag({ name: this.newTagName().trim() }));
      this.newTagName.set('');
      this.tagsRes.reload();
      this.feedbackTone.set('success');
      this.feedback.set(this.i18n.translate('notices.tag'));
    } finally {
      this.busy.set(false);
    }
  }

  protected async deleteTag(id: string): Promise<void> {
    await firstValueFrom(this.taxonomyApi.deleteTag(id));
    this.tagsRes.reload();
    this.coursesRes.reload();
  }

  protected async setCourseCategory(courseId: string, catId: string): Promise<void> {
    await firstValueFrom(this.taxonomyApi.assignCourseCategory(courseId, catId || null));
    this.coursesRes.reload();
    this.categoriesRes.reload();
    this.feedbackTone.set('success');
    this.feedback.set(this.i18n.translate('notices.courseCategory'));
  }

  protected async attachTagToCourse(courseId: string, tagId: string): Promise<void> {
    if (!tagId) return;
    await firstValueFrom(this.taxonomyApi.assignTag('Course', courseId, tagId));
    this.coursesRes.reload();
    this.tagsRes.reload();
  }

  protected async removeTagFromCourse(courseId: string, tagId: string): Promise<void> {
    await firstValueFrom(this.taxonomyApi.removeTagAssignment('Course', courseId, tagId));
    this.coursesRes.reload();
    this.tagsRes.reload();
  }

  protected async saveTranslation(row: TranslationFieldPairDto): Promise<void> {
    const val = this.draftValue(row);
    await firstValueFrom(
      this.contentTranslationsApi.upsertTranslation({
        entityType: row.entityType,
        entityId: row.entityId,
        field: row.field,
        locale: row.targetLocale,
        value: val,
      }),
    );
    this.translationsRes.reload();
    this.feedbackTone.set('success');
    this.feedback.set(this.i18n.translate('notices.translation', { locale: row.targetLocale.toUpperCase() }));
  }
}
