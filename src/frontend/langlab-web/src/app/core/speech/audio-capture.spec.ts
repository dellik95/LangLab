import { AudioCapture } from './audio-capture';

describe('AudioCapture', () => {
  const stop = vi.fn();
  const stream = { getTracks: () => [{ stop }] };
  let recorder: Recorder;
  class Recorder {
    static isTypeSupported = (type: string) => type === 'audio/mp4';
    state = 'inactive';
    mimeType = 'audio/mp4';
    onstop: (() => void) | null = null;
    onerror: (() => void) | null = null;
    ondataavailable: ((event: { data: Blob }) => void) | null = null;
    constructor() { recorder = this; }
    start() { this.state = 'recording'; }
    stop = vi.fn(() => { this.state = 'inactive'; });
  }
  const getUserMedia = vi.fn();
  const revokeObjectURL = vi.fn();
  beforeEach(() => {
    vi.useFakeTimers();
    vi.clearAllMocks();
    getUserMedia.mockResolvedValue(stream);
    vi.stubGlobal('navigator', { mediaDevices: { getUserMedia } });
    vi.stubGlobal('MediaRecorder', Recorder);
    vi.stubGlobal('URL', { createObjectURL: () => 'blob:audio', revokeObjectURL });
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('handles denied permission and recorder construction failure', async () => {
    const capture = new AudioCapture();
    getUserMedia.mockRejectedValueOnce(new Error());
    await capture.start();
    expect(capture.state()).toBe('error');
    vi.stubGlobal('MediaRecorder', class extends Recorder {
      constructor() { super(); throw new Error(); }
    });
    await capture.start();
    expect(capture.state()).toBe('error');
    expect(stop).toHaveBeenCalledOnce();
  });

  it('releases tracks granted after leaving without starting the recorder', async () => {
    const capture = new AudioCapture();
    const start = capture.start();
    expect(capture.state()).toBe('requesting');
    capture.dispose();
    await start;
    expect(stop).toHaveBeenCalledOnce();
    expect(capture.state()).toBe('idle');
    expect(vi.getTimerCount()).toBe(0);
  });

  it('rejects empty recordings and stops twice without repeating cleanup', async () => {
    const capture = new AudioCapture();
    await capture.start();
    vi.advanceTimersByTime(2000);
    expect(capture.seconds()).toBe(2);
    capture.stop();
    capture.stop();
    recorder.onstop?.();
    expect(capture.state()).toBe('error');
    expect(recorder.stop).toHaveBeenCalledOnce();
    expect(stop).toHaveBeenCalledOnce();
    expect(vi.getTimerCount()).toBe(0);
  });

  it('revokes the draft URL, aborts the reader and ignores late callbacks', async () => {
    let finish!: () => void;
    const abort = vi.fn();
    vi.stubGlobal('FileReader', class {
      result = 'data:audio/mp4;base64,QQ==';
      onload!: () => void;
      onabort!: () => void;
      readAsDataURL() { finish = this.onload; }
      abort() { abort(); this.onabort(); }
    });
    const capture = new AudioCapture();
    await capture.start();
    recorder.ondataavailable?.({ data: new Blob(['A']) });
    capture.stop();
    recorder.onstop?.();
    expect(capture.blob()?.type).toBe('audio/mp4');
    const read = capture.read();
    capture.dispose();
    capture.dispose();
    finish();
    expect(await read).toBeNull();
    expect(abort).toHaveBeenCalledOnce();
    expect(revokeObjectURL).toHaveBeenCalledExactlyOnceWith('blob:audio');
    expect(recorder.onstop).toBeNull();
  });
});
