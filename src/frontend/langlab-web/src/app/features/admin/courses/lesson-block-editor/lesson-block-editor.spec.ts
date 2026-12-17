import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of, Subject } from 'rxjs';
import { vi } from 'vitest';
import { LessonBlockEditorComponent } from './lesson-block-editor';
import { BlockEditorStore } from './block-editor.store';
import { LessonEditingApiService, type LessonCmsDetailDto } from '../lesson-editing-api.service';

const json = JSON.stringify({
  sections: [
    {
      id: 's',
      title: 'Test',
      blocks: [
        { id: 'b', title: 'Original', notes: [] },
        { id: 'c', title: 'Other', notes: [] },
      ],
    },
  ],
});
function setup(embedded: boolean) {
  const saved = new Subject<LessonCmsDetailDto>();
  const saveLessonBlocks = vi.fn(() => saved);
  TestBed.configureTestingModule({
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      {
        provide: LessonEditingApiService,
        useValue: {
          getLessonDetail: (id: string) =>
            of({ id, contentJson: json, version: 7, title: 'A', summary: '' }),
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
  }))
    fixture.componentRef.setInput(k, v);
  const store = fixture.debugElement.injector.get(BlockEditorStore);
  const changed = vi.fn();
  fixture.componentInstance.contentJsonChange.subscribe(changed);
  fixture.detectChanges();
  TestBed.tick();
  return { fixture, store, changed, saveLessonBlocks, saved };
}

describe('lesson block editor', () => {
  it('emits only local edits in embedded mode and binds the same input after a reorder', () => {
    const { fixture, store, changed, saveLessonBlocks } = setup(true);
    const input = fixture.nativeElement.querySelector('#blk-title-b') as HTMLInputElement;
    input.focus();
    input.value = 'Draft';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(changed).toHaveBeenCalledOnce();
    fixture.componentRef.setInput('externalContentJson', changed.mock.calls[0][0]);
    fixture.detectChanges();
    store.edit((doc) => doc.sections[0].blocks.reverse());
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#blk-title-b')).toBe(input);
    expect(input.value).toBe('Draft');
    expect(saveLessonBlocks).not.toHaveBeenCalled();
    fixture.componentRef.setInput('lessonId', 'two');
    fixture.componentRef.setInput('externalContentJson', json);
    fixture.detectChanges();
    expect(store.contentJson()).toBe(json);
  });

  it('submits the captured version once and retains a standalone draft on conflict', async () => {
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
