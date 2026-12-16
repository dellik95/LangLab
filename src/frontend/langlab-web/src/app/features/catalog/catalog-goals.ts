import { computed, inject } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of, startWith, switchMap } from 'rxjs';
import { OfflineStorageService } from '../../core/offline/offline-storage.service';
import { ProfileApiService } from '../../core/profile/profile-api.service';
import { SessionStore } from '../../core/session/session.store';

export function injectCatalogGoals(publicPreview = false) {
  const session = inject(SessionStore);
  const offline = inject(OfflineStorageService);
  const profile = inject(ProfileApiService);
  const context = computed(() => publicPreview || !offline.isOnline() ? null : session.learningContext());

  return toSignal(toObservable(context).pipe(
    switchMap(owner => owner
      ? profile.getProfile(owner.language).pipe(
          map(result => result.activeLanguageProfile?.goals ?? []),
          startWith([]),
          catchError(() => of([])),
        )
      : of([])),
  ), { initialValue: [] as readonly string[] });
}
