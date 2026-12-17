import { TestBed } from '@angular/core/testing';
import type { IStreamSubscriber } from '@microsoft/signalr';
import { of } from 'rxjs';
import { TutorApi } from '../../../core/ai/tutor-api.service';
import { TutorTransport, type TutorChunk, type TutorConnection } from './tutor-transport';

describe('TutorTransport', () => {
  function setup() {
    let observer!: IStreamSubscriber<TutorChunk>;
    const dispose = vi.fn();
    const result = { fromIdempotentCache: true };
    const sendTutorMessage = vi.fn(() => of(result));
    const stream = vi.fn(() => ({
      subscribe: (next: IStreamSubscriber<TutorChunk>) => { observer = next; return { dispose }; },
    }));
    const connection: TutorConnection = { start: async () => {}, stop: vi.fn(async () => {}), stream };
    class TestTransport extends TutorTransport {
      protected override connect() { return connection; }
    }
    TestBed.configureTestingModule({ providers: [{ provide: TutorApi, useValue: { sendTutorMessage } }] });
    const adapter = TestBed.runInInjectionContext(() => new TestTransport());
    const request = { content: 'Hola', clientMessageId: 'original' };
    const next = vi.fn();
    const error = vi.fn();
    const sub = adapter.send('A', request, () => true).subscribe({ next, error });
    return { sendTutorMessage, request, next, error, sub, dispose, stream, connection, observer: () => observer };
  }

  it('falls back once with the same id after partial output', async () => {
    const t = setup();
    await Promise.resolve();
    t.observer().next({ type: 'delta', delta: 'Ho' });
    t.observer().error(new Error());
    t.observer().complete();
    expect(t.stream).toHaveBeenCalledWith('StreamReply', 'A', 'Hola', 'original');
    expect(t.sendTutorMessage).toHaveBeenCalledExactlyOnceWith('A', t.request);
    expect(t.next.mock.calls.map(call => call[0])).toEqual(['Ho', '', { fromIdempotentCache: true }]);
    expect(t.dispose).toHaveBeenCalledOnce();
  });

  it('never sends HTTP when leaving during connection or cancelling a live stream', async () => {
    const opening = setup();
    opening.sub.unsubscribe();
    await Promise.resolve();
    expect(opening.stream).not.toHaveBeenCalled();
    expect(opening.sendTutorMessage).not.toHaveBeenCalled();
    TestBed.resetTestingModule();
    const t = setup();
    await Promise.resolve();
    t.sub.unsubscribe();
    t.observer().error(new Error());
    expect(t.dispose).toHaveBeenCalledOnce();
    expect(t.connection.stop).toHaveBeenCalledOnce();
    expect(t.sendTutorMessage).not.toHaveBeenCalled();
  });

  it('treats a domain error as terminal and preserves the error code', async () => {
    const t = setup();
    await Promise.resolve();
    t.observer().next({ type: 'error', errorCode: 'ai.quota' });
    expect(t.error).toHaveBeenCalledWith(expect.objectContaining({ code: 'ai.quota' }));
    expect(t.sendTutorMessage).not.toHaveBeenCalled();
  });
});
