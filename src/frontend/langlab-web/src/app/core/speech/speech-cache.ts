import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom, takeUntil, type Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';
export interface SpeechPlaybackUrl {
  readonly url: string;
  readonly expiresAt: string;
}

const MAX_URL_CACHE_ENTRIES = 120;

const EXPIRY_MARGIN_MS = 30_000;

@Service()
export class SpeechCache {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE_URL);
  private readonly entries = new Map<string, SpeechPlaybackUrl>();

  async resolve(text: string, language: string, voice: string, stop: Observable<void>) {
    const key = JSON.stringify([language.trim().toLowerCase(), voice, text]);
    let result = this.entries.get(key);
    if (!result || !(Date.parse(result.expiresAt) > Date.now() + EXPIRY_MARGIN_MS)) {
      result = await firstValueFrom(this.http.post<SpeechPlaybackUrl>(
        buildApiUrl(this.base, API_ROUTES.speechSynthesize), { text, language, voice },
      ).pipe(takeUntil(stop)));
      this.entries.delete(key);
      if (this.entries.size >= MAX_URL_CACHE_ENTRIES) {
        const oldest = this.entries.keys().next().value;
        if (oldest) this.entries.delete(oldest);
      }
      this.entries.set(key, result);
    }
    return { url: result.url, invalidate: () => {
      if (this.entries.get(key) === result) this.entries.delete(key);
    } };
  }
}
