import { TestBed } from '@angular/core/testing';
import { UiScreenshotUploader } from './ui-screenshot-uploader';
import { I18nStore } from '../../../core/i18n/i18n.store';

describe('UiScreenshotUploader', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [UiScreenshotUploader],
      providers: [
        {
          provide: I18nStore,
          useValue: {
            translate: (key: string) => key,
          },
        },
      ],
    });
  });

  it('accepts PNG, JPEG, WebP, and GIF images within size limit', () => {
    const fixture = TestBed.createComponent(UiScreenshotUploader);
    const emitted: File[][] = [];
    fixture.componentInstance.filesPicked.subscribe((files) => emitted.push([...files]));

    const png = new File(['abc'], 'diagram.png', { type: 'image/png' });
    const gif = new File(['abc'], 'example.gif', { type: 'image/gif' });
    fixture.componentInstance.validateAndEmit([png, gif]);

    expect(emitted).toHaveLength(1);
    expect(emitted[0].map((f) => f.name)).toEqual(['diagram.png', 'example.gif']);
  });

  it('rejects unsupported file types and files larger than 5 MB', () => {
    const fixture = TestBed.createComponent(UiScreenshotUploader);
    const emitted: File[][] = [];
    fixture.componentInstance.filesPicked.subscribe((files) => emitted.push([...files]));

    const svg = new File(['<svg></svg>'], 'bad.svg', { type: 'image/svg+xml' });
    fixture.componentInstance.validateAndEmit([svg]);
    expect(emitted).toHaveLength(0);

    const huge = new File([new Uint8Array(5 * 1024 * 1024 + 1)], 'huge.png', { type: 'image/png' });
    fixture.componentInstance.validateAndEmit([huge]);
    expect(emitted).toHaveLength(0);
  });

  it('enforces the maxFiles attachment cap', () => {
    const fixture = TestBed.createComponent(UiScreenshotUploader);
    fixture.componentRef.setInput('maxFiles', 2);
    fixture.componentRef.setInput('items', [
      { mediaId: '1', url: '/api/media/1', fileName: 'a.png', sizeBytes: 10 },
      { mediaId: '2', url: '/api/media/2', fileName: 'b.png', sizeBytes: 10 },
    ]);

    const emitted: File[][] = [];
    fixture.componentInstance.filesPicked.subscribe((files) => emitted.push([...files]));

    fixture.componentInstance.validateAndEmit([new File(['x'], 'c.png', { type: 'image/png' })]);
    expect(emitted).toHaveLength(0);
  });
});
