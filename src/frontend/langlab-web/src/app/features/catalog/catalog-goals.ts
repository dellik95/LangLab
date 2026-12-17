import { inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { catchError, map, of } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { SessionStore } from '../../core/session/session.store';

export function injectCatalogGoals(publicPreview = false) {
  const session = inject(SessionStore);
  const offline = inject(OfflineStorageService);
  const profile = inject(ProfileApiService);
  return rxResource({
    params: () => publicPreview || !offline.isOnline() ? undefined : session.learningContext() ?? undefined,
    stream: ({ params }) => profile.getProfile(params.language).pipe(
      map(result => result.activeLanguageProfile?.goals ?? []),
      catchError(() => of([])),
    ),
    defaultValue: [] as readonly string[],
  }).value;
}
