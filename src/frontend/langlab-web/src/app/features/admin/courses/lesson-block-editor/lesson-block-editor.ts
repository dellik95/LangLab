import { LessonCmsDetailDto, LessonEditingApiService } from '../lesson-editing-api.service';
import { LessonRevisionsApiService } from '../lesson-revisions-api.service';
import { CdkDrag, CdkDropList, CdkDropListGroup } from '@angular/cdk/drag-drop';
import { PublicationStatusValue } from '../admin-courses-api.service';
import { extractApiError, normalizeHttpError } from '../../../../core/api/api-error.model';
import {
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  DestroyRef,
  untracked,
} from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import {
  HandbookBlockKind,
  parseHandbookJson,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import {
  UiAlert,
  UiBadge,
  UiButton,
  UiCard,
  UiCheckbox,
  UiField,
  UiIcon,
  UiInput,
  UiSelect,
  UiTextarea,
} from '../../../../shared/ui';
import { UiLessonHandbook } from '../../../../shared/ui/lesson-handbook/ui-lesson-handbook';
import {
  createDefaultAlphabetLetters,
  createDefaultBlock,
  STUDIO_BLOCK_PALETTE,
} from './lesson-block-studio.helpers';
import { rxResource } from '@angular/core/rxjs-interop';
import { BlockEditorStore } from './block-editor.store';
import { insertBlock } from './block-document';
import { StudioViewMode, WorkflowAction, BlockToolbar } from './block-toolbar';
import { BlockGenerator } from './block-generator';
import { BlockTemplates } from './block-templates';
import { BlockMedia } from './block-media';
import { BlockSections } from './block-sections';
import { LessonActivities } from './lesson-activities';

type StudioTab = 'blocks' | 'activities' | 'settings';
type PreviewDevice = 'desktop' | 'mobile';

@Component({
  selector: 'll-lesson-block-editor',
  imports: [
    UiAlert,
    UiButton,
    BlockToolbar,
    BlockGenerator,
    BlockTemplates,
    BlockMedia,
    UiCard,
    UiField,
    UiTextarea,
    UiIcon,
    BlockSections,
    LessonActivities,
    UiInput,
    UiSelect,
    UiCheckbox,
    UiBadge,
    UiLessonHandbook,
    TranslatePipe,
    CdkDropListGroup,
    CdkDropList,
    CdkDrag,
  ],
  providers: [BlockEditorStore],
  templateUrl: './lesson-block-editor.html',
})
export class LessonBlockEditorComponent {
  protected readonly store = inject(BlockEditorStore);
  private readonly lessonEditingApi = inject(LessonEditingApiService);
  private readonly lessonRevisionsApi = inject(LessonRevisionsApiService);
  private readonly i18n = inject(I18nStore);
  readonly lessonId = input<string>('preview-lesson');
  readonly targetLanguage = input.required<string>();
  readonly moduleTitle = input<string>('');
  readonly levelCode = input.required<string>();
  readonly embeddedMode = input<boolean>(false);
  readonly externalContentJson = input<string | null>(null);
  readonly externalTitle = input<string>('');
  readonly externalSummary = input<string>('');

  readonly saved = output<LessonCmsDetailDto>();
  readonly contentJsonChange = output<string>();

  protected readonly palette = STUDIO_BLOCK_PALETTE;
  protected readonly viewMode = signal<StudioViewMode>('split');
  protected readonly activeStudioTab = signal<StudioTab>('blocks');
  protected readonly previewDevice = signal<PreviewDevice>('desktop');

  protected readonly status = signal<PublicationStatusValue>('Draft');
  protected readonly statusOptions = computed(() =>
    (['Draft', 'Published', 'Archived'] as const).map((value) => ({
      value,
      label: this.i18n.translate('admin.status' + value),
    })),
  );
  protected readonly changeSummary = signal('');
  protected readonly isDemoPreview = signal(false);
  protected readonly busy = signal(false);

  private readonly destroy = inject(DestroyRef);
  protected readonly detailResource = rxResource({
    params: () => (this.embeddedMode() ? undefined : this.lessonId()),
    stream: ({ params }) => this.lessonEditingApi.getLessonDetail(params),
  });
  protected readonly lessonDetail = signal<LessonCmsDetailDto | null>(null);
  protected readonly parsedHandbook = computed(() => parseHandbookJson(this.store.contentJson()));

  constructor() {
    this.store.onChange = (value) => {
      if (this.embeddedMode()) this.contentJsonChange.emit(value);
    };
    effect(() => {
      this.lessonId();
      const embedded = this.embeddedMode();
      untracked(() => {
        this.busy.set(false);
        this.lessonDetail.set(null);
        this.store.showAiGenerator.set(false);
        this.store.showTemplatesDrawer.set(false);
        this.store.saveTemplateModalBlock.set(null);
        this.store.feedback.set(null);
        this.hydrate(
          embedded ? (this.externalContentJson() ?? '') : '',
          embedded ? this.externalTitle() : '',
        );
        if (!this.store.invalid()) this.viewMode.set('split');
        this.activeStudioTab.set('blocks');
      });
    });
    effect(() => {
      if (this.embeddedMode()) {
        const raw = this.externalContentJson() ?? '';
        const title = this.externalTitle();
        this.store.title.set(title);
        this.store.summary.set(this.externalSummary());
        untracked(() => {
          if (raw && raw !== this.store.contentJson()) this.hydrate(raw, title);
        });
      } else {
        const source = this.detailResource;
        const detail = source.hasValue() ? source.value() : null;
        if (detail?.id === this.lessonId()) untracked(() => this.applyDetail(detail));
      }
    });
  }

  private applyDetail(detail: LessonCmsDetailDto) {
    this.lessonDetail.set(detail);
    this.status.set(detail.status);
    this.store.title.set(detail.title);
    this.store.summary.set(detail.summary);
    this.store.theoryText.set(detail.theoryText);
    this.store.examplesText.set(detail.examplesText);
    this.isDemoPreview.set(detail.isDemoPreview);
    this.changeSummary.set('');
    this.hydrate(detail.contentJson ?? '', detail.title);
  }

  private hydrate(raw: string, title: string) {
    this.store.load(raw, title);
    if (this.store.invalid()) this.viewMode.set('json');
  }

  protected insertBlockFromPalette(
    kind: HandbookBlockKind,
    section = this.store.activeSectionIndex(),
    index?: number,
  ) {
    const item = createDefaultBlock(kind);
    this.store.edit((doc) => {
      const block = insertBlock(doc, section, item, index);
      if (kind === 'alphabet') {
        const target = doc.sections[section] ?? doc.sections[0];
        if (!target.letters.length)
          target.letters = createDefaultAlphabetLetters().map((l) => ({ ...l }));
      }
      this.store.selectedId.set(block.id);
      this.activeStudioTab.set('blocks');
    });
  }

  protected updateDocMeta(
    field: 'location' | 'estimatedMinutes' | 'xpReward',
    value: string,
  ): void {
    this.store.edit((d) => {
      if (field === 'location') d.location = value;
      else if (field === 'estimatedMinutes') d.estimatedMinutes = Number.parseInt(value, 10) || 15;
      else d.xpReward = Number.parseInt(value, 10) || 60;
    });
  }

  protected addObjective(): void {
    this.store.edit((d) => {
      d.objectives.push('');
    });
  }

  protected updateObjective(idx: number, value: string): void {
    this.store.edit((d) => {
      d.objectives[idx] = value;
    });
  }

  protected removeObjective(idx: number): void {
    this.store.edit((d) => {
      d.objectives.splice(idx, 1);
    });
  }

  protected saveBlocks() {
    if (this.store.invalid()) return;
    return this.run(
      (detail) =>
        this.lessonEditingApi.saveLessonBlocks(detail.id, {
          title: this.store.title().trim() || null,
          summary: this.store.summary().trim() || null,
          theoryText: this.store.theoryText(),
          examplesText: this.store.examplesText(),
          contentJson: this.store.contentJson(),
          changeSummary: this.changeSummary().trim() || null,
          isDemoPreview: this.isDemoPreview(),
          status: this.status(),
          expectedVersion: detail.version,
        }),
      'editor.saved',
    );
  }

  protected restore(id: string) {
    if (!confirm(this.i18n.translate('editor.restoreWarning'))) return;
    return this.run(
      (detail) => this.lessonRevisionsApi.restoreLessonRevision(detail.id, id),
      'editor.restored',
      true,
    );
  }

  protected workflow(action: WorkflowAction) {
    const api = this.lessonRevisionsApi;
    switch (action) {
      case 'submit':
        return this.run((d) => api.submitLessonForReview(d.id), 'editor.review');
      case 'approve':
        return this.run((d) => api.approveLessonReview(d.id, null), 'editor.approved');
      case 'reject':
        return this.run(
          (d) => api.rejectLessonReview(d.id, this.i18n.translate('editor.revisionReason')),
          'editor.rejected',
        );
      case 'publish':
        return this.run((d) => api.publishLessonCms(d.id), 'editor.publishedNotice');
    }
  }

  private async run(
    request: (detail: LessonCmsDetailDto) => Observable<LessonCmsDetailDto>,
    key: string,
    replace = false,
  ) {
    const before = this.lessonDetail();
    if (!before || this.busy() || this.embeddedMode() || before.id !== this.lessonId()) return;
    const current = () =>
      !this.destroy.destroyed && before === this.lessonDetail() && this.lessonId() === before.id;
    this.busy.set(true);
    this.store.feedback.set(null);
    try {
      const updated = await firstValueFrom(request(before));
      if (!current() || updated.id !== before.id) return;
      this.busy.set(false);
      if (replace) this.applyDetail(updated);
      else {
        if (key === 'editor.saved' && updated.contentJson !== null) {
          this.store.markSaved(updated.contentJson);
          this.changeSummary.set('');
        }
        this.lessonDetail.set(updated);
        if (this.status() === before.status) this.status.set(updated.status);
      }
      this.store.feedbackTone.set('success');
      this.store.feedback.set(this.i18n.translate(key));
      this.saved.emit(updated);
    } catch (error) {
      if (!current()) return;
      this.busy.set(false);
      this.store.feedbackTone.set('error');
      this.store.feedback.set(
        normalizeHttpError(error).status === 409
          ? this.i18n.translate('editor.versionConflict')
          : extractApiError(error, this.i18n.translate('editor.error')),
      );
    }
  }
}
