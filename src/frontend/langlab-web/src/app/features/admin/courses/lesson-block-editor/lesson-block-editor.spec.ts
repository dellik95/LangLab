import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { of, Subject } from 'rxjs';
import { vi } from 'vitest';
import { LessonBlockEditorComponent } from './lesson-block-editor';
import { BlockEditorStore } from './block-editor.store';
import { LessonEditingApiService, type LessonCmsDetailDto } from '../lesson-editing-api.service';

const json = JSON.stringify({
  schema: 'langlab.lesson.v2',
  sections: [
    {
      id: 's',
      title: 'Test Section',
      blocks: [
        { id: 'b', kind: 'theory', title: 'Original', notes: ['First note'] },
        { id: 'c', kind: 'vocabulary', title: 'Words', notes: [], examples: [{ target: 'Hola', translation: 'Привіт' }] },
      ],
    },
  ],
});

function setup(embedded: boolean) {
  const saved = new Subject<LessonCmsDetailDto>();
  const saveLessonBlocks = vi.fn(() => saved);
  TestBed.configureTestingModule({
    providers: [
      provideRouter([]),
      provideHttpClient(),
      provideHttpClientTesting(),
      {
        provide: LessonEditingApiService,
        useValue: {
          getLessonDetail: (id: string) =>
            of({ id, contentJson: json, version: 7, title: 'A', summary: '', status: 'Draft', reviewStatus: 'Draft' }),
          saveLessonBlocks,
        },
      },
    ],
  });
  const fixture = TestBed.createComponent(LessonBlockEditorComponent);
  for (const [k, v] of Object.entries({
    lessonId: 'one',
    levelCode: 'A1',
    targetLanguage: 'es',
    embeddedMode: embedded,
    externalContentJson: json,
  })) {
    fixture.componentRef.setInput(k, v);
  }
  const store = fixture.debugElement.injector.get(BlockEditorStore);
  const changed = vi.fn();
  fixture.componentInstance.contentJsonChange.subscribe(changed);
  fixture.detectChanges();
  TestBed.tick();
  return { fixture, store, changed, saveLessonBlocks, saved };
}

describe('visual lesson page builder', () => {
  it('renders 3 panels without any JSON editor, syncs inspector edits live to canvas, and preserves focus across reorder', () => {
    const { fixture, store, changed, saveLessonBlocks } = setup(true);
    const host: HTMLElement = fixture.nativeElement;

    // 3 panels present, zero raw JSON textarea
    expect(host.querySelector('ll-builder-library-panel')).not.toBeNull();
    expect(host.querySelector('ll-builder-canvas')).not.toBeNull();
    expect(host.querySelector('ll-builder-inspector-panel')).not.toBeNull();
    expect(host.querySelector('#cms-raw-json')).toBeNull();

    // Editing block title in Right Inspector updates canvas immediately & keeps same input on reorder
    const input = host.querySelector('#blk-title-b') as HTMLInputElement;
    expect(input).not.toBeNull();
    input.focus();
    input.value = 'Draft';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(changed).toHaveBeenCalledOnce();
    expect(host.querySelector('ll-builder-canvas')?.textContent).toContain('First note');

    fixture.componentRef.setInput('externalContentJson', changed.mock.calls[0][0]);
    fixture.detectChanges();

    store.edit((doc) => doc.sections[0].blocks.reverse());
    fixture.detectChanges();

    expect(host.querySelector('#blk-title-b')).toBe(input);
    expect(input.value).toBe('Draft');
    expect(saveLessonBlocks).not.toHaveBeenCalled();

    // Switching lesson reloads fresh document
    fixture.componentRef.setInput('lessonId', 'two');
    fixture.componentRef.setInput('externalContentJson', json);
    fixture.detectChanges();
    expect(store.contentJson()).toBe(json);
  });

  it('submits the captured version once and retains a standalone draft on 409 conflict', async () => {
    const { fixture, store, changed, saveLessonBlocks, saved } = setup(false);
    store.edit((doc) => (doc.sections[0].title = 'Draft'));
    const page = fixture.componentInstance as unknown as { saveBlocks(): Promise<void> };
    const pending = page.saveBlocks();
    void page.saveBlocks();
    expect(saveLessonBlocks).toHaveBeenCalledExactlyOnceWith(
      'one',
      expect.objectContaining({ expectedVersion: 7 }),
    );
    saved.error({ status: 409 });
    await pending;
    expect(store.doc().sections[0].title).toBe('Draft');
    expect(changed).not.toHaveBeenCalled();
  });
});
