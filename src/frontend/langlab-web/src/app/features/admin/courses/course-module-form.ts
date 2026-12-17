import {
  Component,
  computed,
  inject,
  signal,
  DestroyRef,
  linkedSignal,
  input,
  output,
} from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { isApiError } from '../../../core/api/api-error.model';
import { I18nStore } from '../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../core/i18n/translate.pipe';
import {
  UiAlert,
  UiButton,
  UiCard,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiSelectOption,
  UiTextarea,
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
  selector: 'll-course-module-form',
  imports: [
    UiAlert,
    UiCard,
    UiButton,
    UiIcon,
    UiField,
    UiInput,
    UiSelect,
    UiTextarea,
    TranslatePipe,
  ],
  templateUrl: './course-module-form.html',
})
export class CourseModuleForm {
  private readonly api = inject(AdminCoursesApiService);
  private readonly i18n = inject(I18nStore);
  protected readonly saving = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly traceId = signal<string | null>(null);
  private readonly destroy = inject(DestroyRef);
  readonly cancelled = output<void>();
  readonly saved = output<void>();
  readonly courseId = input.required<string>();
  readonly editingModule = input<AdminModuleDetailDto | null>(null);
  protected readonly moduleModel = linkedSignal<ModuleFormModel>(() => {
    const row = this.editingModule();
    return { title: row?.title ?? '', summary: row?.summary ?? '', status: row?.status ?? 'Draft' };
  });

  protected readonly pubStatusOptions = computed<readonly UiSelectOption[]>(() => [
    { value: 'Draft', label: this.i18n.translate('admin.statusDraft') },
    { value: 'Published', label: this.i18n.translate('admin.statusPublished') },
    { value: 'Archived', label: this.i18n.translate('admin.statusArchived') },
  ]);

  protected updateModuleField<K extends keyof ModuleFormModel>(
    field: K,
    value: ModuleFormModel[K],
  ): void {
    this.moduleModel.update((prev) => ({ ...prev, [field]: value }));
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

      if (!this.destroy.destroyed && value === this.moduleModel()) this.saved.emit();
    } catch (error: unknown) {
      this.handleError(error);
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
