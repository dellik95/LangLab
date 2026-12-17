import { signal } from '@angular/core';

const AUDIO_FORMATS = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'];
const SECOND_MS = 1000;
type CaptureState = 'idle' | 'requesting' | 'recording' | 'ready' | 'error';

// One owner per prompt. Changing prompt or withdrawing consent invalidates all callbacks.
export class AudioCapture {
  readonly state = signal<CaptureState>('idle');
  readonly seconds = signal(0);
  readonly blob = signal<Blob | null>(null);
  readonly url = signal<string | null>(null);
  private stream?: MediaStream;
  private recorder?: MediaRecorder;
  private clock?: ReturnType<typeof setInterval>;
  private reader?: FileReader;
  private generation = 0;
  private disposed = false;

  async start(ready?: () => void) {
    if (this.disposed || this.state() === 'requesting' || this.state() === 'recording') return;
    this.reset();
    const id = this.generation;
    this.state.set('requesting');
    try {
      if (!globalThis.navigator?.mediaDevices?.getUserMedia || typeof MediaRecorder === 'undefined') {
        return this.fail();
      }
      const mimeType = AUDIO_FORMATS.find(type => MediaRecorder.isTypeSupported?.(type));
      if (!mimeType && typeof MediaRecorder.isTypeSupported === 'function') return this.fail();
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      if (id !== this.generation) {
        stream.getTracks().forEach(track => track.stop());
        return;
      }
      this.stream = stream;
      const recorder = new MediaRecorder(stream, mimeType ? { mimeType } : undefined);
      this.recorder = recorder;
      const chunks: Blob[] = [];
      recorder.ondataavailable = event => {
        if (id === this.generation && event.data.size) chunks.push(event.data);
      };
      recorder.onerror = () => {
        if (id === this.generation) this.fail();
      };
      recorder.onstop = () => {
        if (id !== this.generation) return;
        this.release();
        const type = (recorder.mimeType || chunks[0]?.type || mimeType)?.split(';')[0];
        if (!type || !chunks.length) return this.fail();
        const blob = new Blob(chunks, { type });
        this.blob.set(blob);
        if (!ready && typeof URL.createObjectURL === 'function') this.url.set(URL.createObjectURL(blob));
        this.state.set('ready');
        ready?.();
      };
      recorder.start();
      this.state.set('recording');
      this.clock = setInterval(() => this.seconds.update(value => value + 1), SECOND_MS);
    } catch {
      if (id === this.generation) this.fail();
    }
  }

  stop() {
    if (this.state() === 'requesting') return this.reset();
    if (!this.recorder || this.recorder.state === 'inactive') return;
    try {
      this.recorder.stop();
      this.stopTracks();
    } catch {
      this.fail();
    }
  }

  read(): Promise<string | null> {
    const blob = this.blob();
    if (!blob || this.reader || this.disposed) return Promise.resolve(null);
    const id = this.generation;
    return new Promise(resolve => {
      const reader = new FileReader();
      this.reader = reader;
      const finish = (value: string | null) => {
        reader.onload = reader.onabort = reader.onerror = null;
        if (this.reader === reader) this.reader = undefined;
        if (!value && id === this.generation) this.fail();
        resolve(id === this.generation ? value : null);
      };
      reader.onload = () => finish(typeof reader.result === 'string' ? reader.result : null);
      reader.onabort = reader.onerror = () => finish(null);
      try { reader.readAsDataURL(blob); } catch { finish(null); }
    });
  }

  reset() {
    this.generation++;
    this.release();
    this.reader?.abort();
    this.reader = undefined;
    const url = this.url();
    if (url) URL.revokeObjectURL(url);
    this.url.set(null);
    this.blob.set(null);
    this.seconds.set(0);
    this.state.set('idle');
  }

  dispose() {
    if (this.disposed) return;
    this.disposed = true;
    this.reset();
  }

  private fail() {
    this.reset();
    this.state.set('error');
  }

  private stopTracks() {
    clearInterval(this.clock);
    this.clock = undefined;
    this.stream?.getTracks().forEach(track => track.stop());
    this.stream = undefined;
  }

  private release() {
    const recorder = this.recorder;
    this.recorder = undefined;
    if (recorder) {
      recorder.ondataavailable = recorder.onstop = recorder.onerror = null;
      if (recorder.state !== 'inactive') {
        try { recorder.stop(); } catch { /* Tracks are released independently. */ }
      }
    }
    this.stopTracks();
  }
}
