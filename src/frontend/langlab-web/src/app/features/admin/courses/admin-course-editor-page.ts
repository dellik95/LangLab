import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { Component, computed, inject, resource, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  BadgeTone,
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
  UiStateBox,
  UiTabItem,
  UiTabs,
  UiTextarea,
} from '../../../shared/ui';
import { AdminCmsApiService } from '../admin-cms-api.service';
import {
  AdminCoursesApiService,
  AdminLessonDetailDto,
  AdminModuleDetailDto,
  PublicationStatusValue,
} from './admin-courses-api.service';
import { ModuleLessonGenerator } from './module-lesson-generator';
import { LessonBlockEditorComponent } from './lesson-block-editor/lesson-block-editor';

interface ModuleFormModel {
  title: string;
  summary: string;
  status: PublicationStatusValue;
}

interface LessonFormModel {
  slug: string;
  title: string;
  summary: string;
  theoryText: string;
  examplesText: string;
  position: number;
  status: PublicationStatusValue;
}

@Component({
  selector: 'll-admin-course-editor-page',
  imports: [
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    LessonBlockEditorComponent,
    ModuleLessonGenerator,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiField,
    UiIcon,
    UiInput,
    UiSelect,
    UiStateBox,
    UiTabs,
    UiTextarea,
  ],
  templateUrl: './admin-course-editor-page.html',
})
export class AdminCourseEditorPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AdminCoursesApiService);
  private readonly cmsApi = inject(AdminCmsApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly activeTab = signal<string>('structure');
  protected readonly blockEditorLesson = signal<{ id: string; moduleTitle: string } | null>(null);
  protected readonly courseId = signal(this.route.snapshot.paramMap.get('id') ?? '');
  protected readonly showModuleForm = signal(false);
  protected readonly editingModule = signal<AdminModuleDetailDto | null>(null);
  protected readonly moduleToDelete = signal<AdminModuleDetailDto | null>(null);

  protected readonly aiModuleId = signal<string | null>(null);
  protected readonly activeLessonModuleId = signal<string | null>(null);
  protected readonly editingLesson = signal<AdminLessonDetailDto | null>(null);
  protected readonly lessonToDelete = signal<AdminLessonDetailDto | null>(null);
  protected readonly pendingCourseStatus = signal<PublicationStatusValue | null>(null);

  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly moduleModel = signal<ModuleFormModel>({
    title: '',
    summary: '',
    status: 'Draft',
  });

  protected readonly lessonModel = signal<LessonFormModel>({
    slug: '',
    title: '',
    summary: '',
    theoryText: '',
    examplesText: '',
    position: 1,
    status: 'Draft',
  });

  protected readonly editorTabs = computed<readonly UiTabItem[]>(() => [
    { id: 'structure', label: this.i18n.translate('admin.cmsStructureTab'), iconName: 'layers' },
    { id: 'blocks', label: this.i18n.translate('admin.cmsBlockEditorTab'), iconName: 'code' },
  ]);

  protected readonly pubStatusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'Draft', label: this.i18n.translate('admin.statusDraft') },
    { value: 'Published', label: this.i18n.translate('admin.statusPublished') },
    { value: 'Archived', label: this.i18n.translate('admin.statusArchived') },
  ]);

  protected updateModuleField<K extends keyof ModuleFormModel>(field: K, value: ModuleFormModel[K]): void {
    this.moduleModel.update((prev) => ({ ...prev, [field]: value }));
  }

  protected updateLessonField<K extends keyof LessonFormModel>(field: K, value: LessonFormModel[K]): void {
    this.lessonModel.update((prev) => ({ ...prev, [field]: value }));
  }

  protected openLessonBlockEditor(mod: AdminModuleDetailDto, lesson: AdminLessonDetailDto): void {
    this.blockEditorLesson.set({ id: lesson.id, moduleTitle: mod.title });
    this.activeTab.set('blocks');
  }

  protected onBlockEditorSaved(): void {
    this.courseResource.reload();
  }

  protected readonly courseResource = resource({
    params: () => this.courseId(),
    loader: ({ params }) => firstValueFrom(this.api.getCourse(params)),
  });

  protected readonly course = computed(() => this.courseResource.value() ?? null);
  protected readonly modules = computed(() => this.course()?.modules ?? []);

  protected statusTone(status: PublicationStatusValue): BadgeTone {
    switch (status) {
      case 'Published':
        return 'success';
      case 'Archived':
        return 'neutral';
      default:
        return 'warning';
    }
  }

  protected statusLabelKey(status: PublicationStatusValue): string {
    switch (status) {
      case 'Published':
        return 'admin.statusPublished';
      case 'Archived':
        return 'admin.statusArchived';
      default:
        return 'admin.statusDraft';
    }
  }

  protected openCreateModule(): void {
    this.editingModule.set(null);
    this.errorMessage.set(null);
    this.moduleModel.set({ title: '', summary: '', status: 'Draft' });
    this.showModuleForm.set(true);
  }

  protected openEditModule(module: AdminModuleDetailDto): void {
    this.editingModule.set(module);
    this.errorMessage.set(null);
    this.moduleModel.set({
      title: module.title,
      summary: module.summary,
      status: module.status,
    });
    this.showModuleForm.set(true);
  }

  protected closeModuleForm(): void {
    this.showModuleForm.set(false);
    this.editingModule.set(null);
  }

  protected openCreateLesson(module: AdminModuleDetailDto): void {
    this.activeLessonModuleId.set(module.id);
    this.editingLesson.set(null);
    this.errorMessage.set(null);
    this.lessonModel.set({
      slug: '',
      title: '',
      summary: '',
      theoryText: '',
      examplesText: '',
      position: module.lessons.length + 1,
      status: 'Draft',
    });
  }

  protected openEditLesson(lesson: AdminLessonDetailDto): void {
    this.activeLessonModuleId.set(lesson.moduleId);
    this.editingLesson.set(lesson);
    this.errorMessage.set(null);
    this.lessonModel.set({
      slug: lesson.slug,
      title: lesson.title,
      summary: lesson.summary,
      theoryText: lesson.theoryText,
      examplesText: lesson.examplesText,
      position: lesson.position,
      status: lesson.status,
    });
  }

  protected closeLessonForm(): void {
    this.activeLessonModuleId.set(null);
    this.editingLesson.set(null);
  }

  protected async saveModule(event: Event): Promise<void> {
    event.preventDefault();
    if (this.saving()) {
      return;
    }

    const value = this.moduleModel();
    if (!value.title.trim()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const editing = this.editingModule();
      if (editing) {
        await firstValueFrom(
          this.api.updateModule(editing.id, {
            title: value.title.trim(),
            summary: value.summary.trim(),
            status: value.status,
            expectedVersion: editing.version,
          }),
        );
      } else {
        await firstValueFrom(
          this.api.createModule(this.courseId(), {
            title: value.title.trim(),
            summary: value.summary.trim(),
          }),
        );
      }

      this.closeModuleForm();
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async saveLesson(event: Event): Promise<void> {
    event.preventDefault();
    const moduleId = this.activeLessonModuleId();
    if (!moduleId || this.saving()) {
      return;
    }

    const value = this.lessonModel();
    if (!value.title.trim() || (!this.editingLesson() && !value.slug.trim())) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);

    try {
      const editing = this.editingLesson();
      if (editing) {
        await firstValueFrom(
          this.api.updateLesson(editing.id, {
            title: value.title.trim(),
            summary: value.summary.trim(),
            theoryText: value.theoryText,
            examplesText: value.examplesText,
            position: Number(value.position) || editing.position,
            status: value.status,
            expectedVersion: editing.version,
          }),
        );
      } else {
        await firstValueFrom(
          this.api.createLesson(moduleId, {
            slug: value.slug.trim().toLowerCase(),
            title: value.title.trim(),
            summary: value.summary.trim(),
            theoryText: value.theoryText,
            examplesText: value.examplesText,
            position: Number(value.position) || null,
          }),
        );
      }

      this.closeLessonForm();
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async moveModule(index: number, delta: -1 | 1): Promise<void> {
    const list = [...this.modules()];
    const target = index + delta;
    if (target < 0 || target >= list.length || this.saving()) {
      return;
    }

    const [moved] = list.splice(index, 1);
    list.splice(target, 0, moved);

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await firstValueFrom(
        this.api.reorderModules(
          this.courseId(),
          list.map((m) => m.id),
        ),
      );
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async onModuleDrop(event: CdkDragDrop<readonly AdminModuleDetailDto[]>): Promise<void> {
    if (event.previousIndex === event.currentIndex || this.saving()) return;
    const list = [...this.modules()];
    moveItemInArray(list, event.previousIndex, event.currentIndex);
    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await firstValueFrom(this.api.reorderModules(this.courseId(), list.map((m) => m.id)));
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async moveLessonInModule(mod: AdminModuleDetailDto, index: number, delta: -1 | 1): Promise<void> {
    const list = [...mod.lessons];
    const target = index + delta;
    if (target < 0 || target >= list.length || this.saving()) return;
    const [moved] = list.splice(index, 1);
    list.splice(target, 0, moved);
    await this.persistLessonOrder(mod.id, list.map((l) => l.id));
  }

  protected async onLessonDrop(mod: AdminModuleDetailDto, event: CdkDragDrop<readonly AdminLessonDetailDto[]>): Promise<void> {
    if (event.previousIndex === event.currentIndex || this.saving()) return;
    const list = [...mod.lessons];
    moveItemInArray(list, event.previousIndex, event.currentIndex);
    await this.persistLessonOrder(mod.id, list.map((l) => l.id));
  }

  private async persistLessonOrder(moduleId: string, orderedIds: readonly string[]): Promise<void> {
    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await firstValueFrom(this.cmsApi.reorderLessons(moduleId, orderedIds));
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
    } finally {
      this.saving.set(false);
    }
  }

  protected async confirmDeleteModule(): Promise<void> {
    const target = this.moduleToDelete();
    if (!target || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await firstValueFrom(this.api.deleteModule(target.id));
      this.moduleToDelete.set(null);
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
      this.moduleToDelete.set(null);
    } finally {
      this.saving.set(false);
    }
  }

  protected async confirmDeleteLesson(): Promise<void> {
    const target = this.lessonToDelete();
    if (!target || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    try {
      await firstValueFrom(this.api.deleteLesson(target.id));
      this.lessonToDelete.set(null);
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
      this.lessonToDelete.set(null);
    } finally {
      this.saving.set(false);
    }
  }

  protected async confirmCourseStatusChange(): Promise<void> {
    const course = this.course();
    const targetStatus = this.pendingCourseStatus();
    if (!course || !targetStatus || this.saving()) {
      return;
    }

    this.saving.set(true);
    this.errorMessage.set(null);
    this.traceId.set(null);
    try {
      await firstValueFrom(
        this.api.changeStatus(course.id, {
          targetStatus,
          expectedVersion: course.version,
        }),
      );
      this.pendingCourseStatus.set(null);
      this.courseResource.reload();
    } catch (error: unknown) {
      this.handleError(error);
      this.pendingCourseStatus.set(null);
    } finally {
      this.saving.set(false);
    }
  }

  private handleError(error: unknown): void {
    if (isApiError(error)) {
      this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
      this.traceId.set(error.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }
}
