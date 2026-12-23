import { rxResource } from '@angular/core/rxjs-interop';
import { statusLabelKey, statusTone } from './course-status';
import { CourseLessonForm } from './course-lesson-form';
import { CourseModuleForm } from './course-module-form';
import { LessonEditingApiService } from './lesson-editing-api.service';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiConfirmDialog,
  UiIcon,
  UiModal,
  UiStateBox,
  UiTabItem,
  UiTabs,
} from '../../../shared/ui';
import {
  AdminCoursesApiService,
  AdminLessonDetailDto,
  AdminModuleDetailDto,
  PublicationStatusValue,
} from './admin-courses-api.service';
import { CourseDetailsForm } from './course-details-form';
import { ModuleLessonGenerator } from './module-lesson-generator';
import { LessonBlockEditorComponent } from './lesson-block-editor/lesson-block-editor';

@Component({
  selector: 'll-admin-course-editor-page',
  imports: [
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    LessonBlockEditorComponent,
    ModuleLessonGenerator,
    CourseDetailsForm,
    CourseLessonForm,
    CourseModuleForm,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiIcon,
    UiModal,
    UiStateBox,
    UiTabs,
  ],
  host: {
    '(window:beforeunload)': 'onBeforeUnload($event)',
  },
  templateUrl: './admin-course-editor-page.html',
})
export class AdminCourseEditorPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AdminCoursesApiService);
  private readonly lessonEditingApi = inject(LessonEditingApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly detailsOpen = signal(false);
  protected readonly activeTab = signal<string>('structure');
  protected readonly blockEditorLesson = signal<{ id: string; moduleTitle: string } | null>(null);
  protected readonly courseId = signal(this.route.snapshot.paramMap.get('id') ?? '');
  protected readonly showModuleForm = signal(false);
  protected readonly editingModule = signal<AdminModuleDetailDto | null>(null);
  protected readonly moduleToDelete = signal<AdminModuleDetailDto | null>(null);

  protected readonly aiModuleId = signal<string | null>(null);
  protected readonly lessonParent = signal<AdminModuleDetailDto | null>(null);
  protected readonly lessonToDelete = signal<AdminLessonDetailDto | null>(null);
  protected readonly pendingCourseStatus = signal<PublicationStatusValue | null>(null);

  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  protected readonly lessonDirty = signal(false);
  protected readonly pendingLeaveResolver = signal<((allow: boolean) => void) | null>(null);

  protected readonly hasUnsavedChanges = computed(
    () =>
      this.lessonDirty() ||
      this.detailsOpen() ||
      this.showModuleForm() ||
      this.lessonParent() !== null,
  );

  protected readonly editorTabs = computed<readonly UiTabItem[]>(() => [
    { id: 'structure', label: this.i18n.translate('admin.cmsStructureTab'), iconName: 'layers' },
    { id: 'blocks', label: this.i18n.translate('admin.cmsBlockEditorTab'), iconName: 'code' },
  ]);

  confirmLeave(): Promise<boolean> {
    if (!this.hasUnsavedChanges()) return Promise.resolve(true);
    return new Promise<boolean>((resolve) => {
      this.pendingLeaveResolver.set(resolve);
    });
  }

  protected resolveLeave(allow: boolean): void {
    const resolver = this.pendingLeaveResolver();
    this.pendingLeaveResolver.set(null);
    if (allow) {
      this.lessonDirty.set(false);
      this.detailsOpen.set(false);
      this.showModuleForm.set(false);
      this.lessonParent.set(null);
    }
    resolver?.(allow);
  }

  protected onBeforeUnload(event: BeforeUnloadEvent): void {
    if (!this.hasUnsavedChanges()) return;
    event.preventDefault();
    event.returnValue = '';
  }

  protected async onTabChange(nextTab: string): Promise<void> {
    if (nextTab === this.activeTab()) return;
    if (this.activeTab() === 'blocks' && this.lessonDirty()) {
      const ok = await this.confirmLeave();
      if (!ok) return;
    }
    this.activeTab.set(nextTab);
  }

  protected async openLessonBlockEditor(mod: AdminModuleDetailDto, lesson: AdminLessonDetailDto): Promise<void> {
    if (this.blockEditorLesson()?.id !== lesson.id && this.lessonDirty()) {
      const ok = await this.confirmLeave();
      if (!ok) return;
    }
    this.lessonDirty.set(false);
    this.blockEditorLesson.set({ id: lesson.id, moduleTitle: mod.title });
    this.activeTab.set('blocks');
  }

  protected onBlockEditorSaved(): void {
    this.lessonDirty.set(false);
    this.courseResource.reload();
  }

  protected readonly courseResource = rxResource({
    params: () => this.courseId(),
    stream: ({ params }) => this.api.getCourse(params),
  });

  protected readonly course = computed(() => this.courseResource.hasValue() ? this.courseResource.value() : null);
  protected readonly modules = computed(() => this.course()?.modules ?? []);
  protected readonly aiTargetModule = computed(() => {
    const id = this.aiModuleId();
    return id ? (this.modules().find((m) => m.id === id) ?? null) : null;
  });

  protected readonly statusTone = statusTone;
  protected readonly statusLabelKey = statusLabelKey;

  protected openCreateModule(): void {
    this.editingModule.set(null);
    this.errorMessage.set(null);
    this.showModuleForm.set(true);
  }

  protected openEditModule(module: AdminModuleDetailDto): void {
    this.editingModule.set(module);
    this.errorMessage.set(null);
    this.showModuleForm.set(true);
  }

  protected closeModuleForm(): void {
    this.showModuleForm.set(false);
    this.editingModule.set(null);
  }

  protected openCreateLesson(module: AdminModuleDetailDto): void {
    this.lessonParent.set(module);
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
      await firstValueFrom(this.lessonEditingApi.reorderLessons(moduleId, orderedIds));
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
