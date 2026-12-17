import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { API_ROUTES } from '../constants/api-routes';
import { SpeechService } from './speech.service';

it('cancels a superseded synthesis request and prevents playback after navigation', async () => {
  TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])] });
  const api = TestBed.inject(HttpTestingController);
  const speech = TestBed.inject(SpeechService);
  const audio = vi.fn();
  vi.stubGlobal('Audio', audio);
  try {
    const first = speech.speak('uno', 'es');
    api.expectOne(API_ROUTES.speechVoices + '?language=es').flush({
      enabled: true, defaultVoice: 'voice', voices: [{ id: 'voice', language: 'es', label: 'Test' }],
    });
    await Promise.resolve();
    await Promise.resolve();
    const stale = api.expectOne(API_ROUTES.speechSynthesize);
    const second = speech.speak('dos', 'es');
    expect(stale.cancelled).toBe(true);
    await first;
    expect(speech.speakingText()).toBe('dos');
    const current = api.expectOne(API_ROUTES.speechSynthesize);
    await TestBed.inject(Router).navigateByUrl('/');
    await second;
    expect(current.cancelled).toBe(true);
    expect(audio).not.toHaveBeenCalled();
    expect(speech.isSpeaking()).toBe(false);
    api.verify();
  } finally { vi.unstubAllGlobals(); }
});
