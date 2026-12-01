import { Component, computed, inject, resource, signal } from '@angular/core';
import { form, FormField, required } from '@angular/forms/signals';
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
  UiStateBox,
} from '../../../shared/ui';
import {
  AdminCoursesApiService,
  AdminModuleDetailDto,
  PublicationStatusValue,
} from './admin-courses-api.service';

interface ModuleFormModel {
  title: string;
  summary: string;
  status: PublicationStatusValue;
}

@Component({
  selector: 'll-admin-course-editor-page',
  imports: [
    FormField,
    RouterLink,
    TranslatePipe,
    UiAlert,
    UiBadge,
    UiButton,
    UiCard,
    UiConfirmDialog,
    UiField,
    UiStateBox,
  ],
  templateUrl: './admin-course-editor-page.html',
})
export class AdminCourseEditorPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(AdminCoursesApiService);
  private readonly i18n = inject(I18nStore);

  protected readonly courseId = signal(this.route.snapshot.paramMap.get('id') ?? '');
  protected readonly showModuleForm = signal(false);
  protected readonly editingModule = signal<AdminModuleDetailDto | null>(null);
  protected readonly moduleToDelete = signal<AdminModuleDetailDto | null>(null);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);

  protected readonly moduleModel = signal<ModuleFormModel>({
    title: '',
    summary: '',
    status: 'Draft',
  });

  protected readonly moduleForm = form(this.moduleModel, (schema) => {
    required(schema.title);
  });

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

  private handleError(error: unknown): void {
    if (isApiError(error)) {
      this.errorMessage.set(error.detail || this.i18n.translate('common.errorGeneric'));
      this.traceId.set(error.traceId);
    } else {
      this.errorMessage.set(this.i18n.translate('common.errorGeneric'));
    }
  }
}
