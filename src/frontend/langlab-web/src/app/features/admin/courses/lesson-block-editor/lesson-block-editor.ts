import { CdkDropListGroup } from '@angular/cdk/drag-drop';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { firstValueFrom, Observable } from 'rxjs';
import { extractApiError, normalizeHttpError } from '../../../../core/api/api-error.model';
import { I18nStore } from '../../../../core/i18n/i18n.store';
import { TranslatePipe } from '../../../../core/i18n/translate.pipe';
import type {
  HandbookBlock,
  HandbookBlockKind,
} from '../../../../shared/ui/lesson-handbook/handbook.models';
import { UiAlert, UiButton, UiIcon } from '../../../../shared/ui';
import type { PublicationStatusValue } from '../admin-courses-api.service';
import { LessonCmsDetailDto, LessonEditingApiService } from '../lesson-editing-api.service';
import { LessonRevisionsApiService } from '../lesson-revisions-api.service';
import { insertBlock, insertBlocks } from './block-document';
import { BlockEditorStore } from './block-editor.store';
import { BlockGenerator } from './block-generator';
import { BlockMedia } from './block-media';
import { BlockTemplates } from './block-templates';
import { BlockToolbar, type WorkflowAction } from './block-toolbar';
import { BuilderCanvas } from './builder-canvas';
import { BuilderInspectorPanel } from './builder-inspector-panel';
import { BuilderLibraryPanel } from './builder-library-panel';
import {
  createDefaultBlock,
  type StarterTemplatePreset,
} from './lesson-block-studio.helpers';

@Component({
  selector: 'll-lesson-block-editor',
  imports: [
    UiAlert,
    UiButton,
    UiIcon,
    BlockToolbar,
    BlockGenerator,
    BlockTemplates,
    BlockMedia,
    BuilderLibraryPanel,
    BuilderCanvas,
    BuilderInspectorPanel,
    TranslatePipe,
    CdkDropListGroup,
  ],
  providers: [BlockEditorStore],
  host: {
    '(document:keydown)': 'onKeydown($event)',
  },
  templateUrl: './lesson-block-editor.html',
})
export class LessonBlockEditorComponent {
  protected readonly store = inject(BlockEditorStore);
  private readonly lessonEditingApi = inject(LessonEditingApiService);
  private readonly lessonRevisionsApi = inject(LessonRevisionsApiService);
  private readonly i18n = inject(I18nStore);
  private readonly destroy = inject(DestroyRef);

  private readonly libraryPanel = viewChild(BuilderLibraryPanel);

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
  readonly dirtyChange = output<boolean>();

  protected readonly status = signal<PublicationStatusValue>('Draft');
  protected readonly changeSummary = signal('');
  protected readonly isDemoPreview = signal(false);
  protected readonly busy = signal(false);

  protected readonly detailResource = rxResource({
    params: () => (this.embeddedMode() ? undefined : this.lessonId()),
    stream: ({ params }) => this.lessonEditingApi.getLessonDetail(params),
  });
  protected readonly lessonDetail = signal<LessonCmsDetailDto | null>(null);

  readonly hasUnsavedChanges = computed(() => {
    if (this.embeddedMode()) return false;
    const detail = this.lessonDetail();
    if (!detail) return false;
    return (
      this.store.isDirty() ||
      this.store.title() !== detail.title ||
      this.store.summary() !== detail.summary ||
      this.status() !== detail.status ||
      this.isDemoPreview() !== detail.isDemoPreview
    );
  });

  constructor() {
    this.store.onChange = (value) => {
      if (this.embeddedMode()) this.contentJsonChange.emit(value);
    };

    effect(() => {
      this.dirtyChange.emit(this.hasUnsavedChanges());
    });

    effect(() => {
      this.lessonId();
      const embedded = this.embeddedMode();
      untracked(() => {
        this.busy.set(false);
        this.lessonDetail.set(null);
        this.store.showAiGenerator.set(false);
        this.store.saveTemplateModalBlock.set(null);
        this.store.feedback.set(null);
        this.store.load(
          embedded ? (this.externalContentJson() ?? '') : '',
          embedded ? this.externalTitle() : '',
        );
      });
    });

    effect(() => {
      if (this.embeddedMode()) {
        const raw = this.externalContentJson() ?? '';
        const title = this.externalTitle();
        this.store.title.set(title);
        this.store.summary.set(this.externalSummary());
        untracked(() => {
          if (raw && raw !== this.store.contentJson()) {
            this.store.load(raw, title);
          }
        });
      } else {
        const detail = this.detailResource.hasValue() ? this.detailResource.value() : null;
        if (detail?.id === this.lessonId()) {
          untracked(() => this.applyDetail(detail));
        }
      }
    });
  }

  private applyDetail(detail: LessonCmsDetailDto): void {
    this.lessonDetail.set(detail);
    this.status.set(detail.status);
    this.store.title.set(detail.title);
    this.store.summary.set(detail.summary);
    this.isDemoPreview.set(detail.isDemoPreview);
    this.changeSummary.set('');
    this.store.load(detail.contentJson ?? '', detail.title);
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Escape') {
      if (this.store.quickInsertAnchor()) {
        this.store.quickInsertAnchor.set(null);
      } else if (this.store.focusFullscreen()) {
        this.store.focusFullscreen.set(false);
      }
      return;
    }

    const target = event.target as HTMLElement | null;
    const isInput =
      target?.tagName === 'INPUT' ||
      target?.tagName === 'TEXTAREA' ||
      target?.tagName === 'SELECT' ||
      target?.isContentEditable;
    if (isInput) return;

    const mod = event.ctrlKey || event.metaKey;
    if (mod && event.key.toLowerCase() === 'z' && !event.shiftKey) {
      event.preventDefault();
      this.store.undo();
    } else if (mod && (event.key.toLowerCase() === 'y' || (event.key.toLowerCase() === 'z' && event.shiftKey))) {
      event.preventDefault();
      this.store.redo();
    }
  }

  protected insertKind(kind: HandbookBlockKind, section?: number, index?: number): void {
    const loc = this.store.selectedBlockLocation();
    const targetSec = section ?? loc?.sectionIndex ?? this.store.activeSectionIndex();
    const targetIdx = index ?? (loc ? loc.blockIndex + 1 : undefined);
    this.store.edit((doc) => {
      const created = insertBlock(doc, targetSec, createDefaultBlock(kind), targetIdx);
      const sec = doc.sections[targetSec] ?? doc.sections[0];
      this.store.activeSectionIndex.set(Math.min(targetSec, doc.sections.length - 1));
      this.store.selection.set({ kind: 'block', sectionId: sec.id, blockId: created.id });
      this.store.inspectorTab.set('content');
      this.store.rightPanelOpen.set(true);
    });
  }

  protected insertStarterTemplate(tpl: StarterTemplatePreset): void {
    this.insertBlocksAfterSelected(tpl.createBlocks());
  }

  protected insertBlocksAfterSelected(blocks: readonly HandbookBlock[]): void {
    if (blocks.length === 0) return;
    const loc = this.store.selectedBlockLocation();
    const targetSec = loc?.sectionIndex ?? this.store.activeSectionIndex();
    const targetIdx = loc ? loc.blockIndex + 1 : undefined;
    this.store.edit((doc) => {
      const created = insertBlocks(doc, targetSec, blocks, targetIdx);
      const sec = doc.sections[targetSec] ?? doc.sections[0];
      if (created.length > 0 && sec) {
        this.store.activeSectionIndex.set(Math.min(targetSec, doc.sections.length - 1));
        this.store.selection.set({ kind: 'block', sectionId: sec.id, blockId: created[0].id });
        this.store.inspectorTab.set('content');
        this.store.rightPanelOpen.set(true);
      }
    });
  }

  protected scrollToCanvasElement(elementId: string): void {
    document.getElementById(elementId)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }

  protected onTemplateSaved(): void {
    this.libraryPanel()?.reloadCustomTemplates();
  }

  protected saveBlocks() {
    if (this.store.invalid()) return;
    return this.run(
      (detail) =>
        this.lessonEditingApi.saveLessonBlocks(detail.id, {
          title: this.store.title().trim() || null,
          summary: this.store.summary().trim() || null,
          theoryText: '',
          examplesText: '',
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
    );
  }

  protected workflow(action: WorkflowAction) {
    let comment: string | null = null;
    if (action === 'reject') {
      comment = prompt(this.i18n.translate('admin.cmsRejectReview'));
      if (comment === null) return;
    }
    const labels: Record<WorkflowAction, string> = {
      submit: 'editor.review',
      approve: 'editor.approved',
      reject: 'editor.rejected',
      publish: 'editor.publishedNotice',
    };
    return this.run((detail) => {
      if (action === 'submit') return this.lessonRevisionsApi.submitLessonForReview(detail.id);
      if (action === 'approve') return this.lessonRevisionsApi.approveLessonReview(detail.id);
      if (action === 'reject') return this.lessonRevisionsApi.rejectLessonReview(detail.id, comment ?? '');
      return this.lessonRevisionsApi.publishLessonCms(detail.id);
    }, labels[action]);
  }

  private async run(
    request: (detail: LessonCmsDetailDto) => Observable<LessonCmsDetailDto>,
    successKey: string,
  ): Promise<void> {
    const detail = this.lessonDetail();
    if (!detail || this.busy()) return;
    const id = detail.id;
    this.busy.set(true);
    this.store.feedback.set(null);
    try {
      const updated = await firstValueFrom(request(detail));
      if (this.destroy.destroyed || this.lessonId() !== id) return;
      this.applyDetail(updated);
      this.store.markSaved(updated.contentJson ?? this.store.contentJson());
      this.saved.emit(updated);
      this.store.feedbackTone.set('success');
      this.store.feedback.set(this.i18n.translate(successKey));
    } catch (error: unknown) {
      if (this.destroy.destroyed || this.lessonId() !== id) return;
      const normalized = normalizeHttpError(error);
      this.store.feedbackTone.set('error');
      this.store.feedback.set(
        normalized.status === 409
          ? this.i18n.translate('editor.versionConflict')
          : extractApiError(error, this.i18n.translate('editor.error')),
      );
    } finally {
      if (!this.destroy.destroyed && this.lessonId() === id) this.busy.set(false);
    }
  }
}
