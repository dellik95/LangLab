import { HttpErrorResponse } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, of, shareReplay, tap, throwError } from 'rxjs';
import { ApiErrorKind, isApiError, normalizeHttpError } from '../api/api-error.model';
import { AuthApiService } from '../auth/auth-api.service';
import { DEFAULT_LOCALES, HttpStatus } from '../constants/app.constants';
import { I18nStore, UiLocale } from '../i18n/i18n.store';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { ProfileApiService } from '../profile/profile-api.service';
import { AuthSessionDto, SessionStore } from './session.store';

function isNetworkFailure(error: unknown): boolean {
  if (typeof navigator !== 'undefined' && navigator.onLine === false) {
    return true;
  }
  if (isApiError(error)) {
    return error.kind === ApiErrorKind.Network || error.status === 0;
  }
  if (error instanceof HttpErrorResponse) {
    return error.status === 0;
  }
  return false;
}

@Service()
export class SessionCoordinator {
  private readonly authApi = inject(AuthApiService);
  private readonly profileApi = inject(ProfileApiService);
  private readonly i18n = inject(I18nStore);
  private readonly offlineStorage = inject(OfflineStorageService);
  private readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  private inflightRefresh?: { generation: number; result: Observable<AuthSessionDto> };

  establishOnlineSession(session: AuthSessionDto): void {
    this.sessionStore.setSession(session);
    const savedLocale = session.user.uiLocale?.trim().toLowerCase();
    if (savedLocale === DEFAULT_LOCALES.en || savedLocale === DEFAULT_LOCALES.uk) {
      this.i18n.setLocale(savedLocale);
    }
    if (this.sessionStore.hasOfflineAccess()) {
      void this.offlineStorage.saveOfflineSessionSnapshot(session.user);
      void this.offlineStorage.hydrateIndex(session.user.id);
    } else {
      void this.offlineStorage.clearAllPrivateData();
    }
  }

  changeUiLocale(locale: UiLocale): void {
    this.i18n.setLocale(locale);
    if (!this.sessionStore.isAuthenticated() || this.sessionStore.isOfflineSession()) {
      return;
    }

    this.sessionStore.patchUserUiLocale(locale);
    const updatedUser = this.sessionStore.user();
    if (updatedUser && this.sessionStore.hasOfflineAccess()) {
      void this.offlineStorage.saveOfflineSessionSnapshot(updatedUser);
    }

    this.profileApi.updateUiLocale(locale).subscribe({
      error: () => {
        // Keep the optimistic local UI locale change if the network call fails transiently.
      },
    });
  }

  expireSession(expectedToken: string | null): void {
    if (expectedToken !== this.sessionStore.accessToken()) return;
    const redirect = this.sessionStore.isAuthenticated() && !this.router.url.startsWith('/auth/');
    this.sessionStore.clearSession();
    void this.offlineStorage.clearAllPrivateData();
    if (redirect) {
      void this.router.navigate(['/auth/login'], {
        queryParams: { returnUrl: this.router.url },
      });
    }
  }

  refreshSingleFlight(): Observable<AuthSessionDto> {
    const generation = this.sessionStore.sessionGeneration();
    if (this.inflightRefresh?.generation === generation) return this.inflightRefresh.result;

    const token = this.sessionStore.accessToken();
    const stillCurrent = () =>
      this.sessionStore.sessionGeneration() === generation && this.sessionStore.accessToken() === token;
    const result = this.authApi.refresh().pipe(
      // Only rejection of the refresh credentials expires the shared session.
      catchError((error: unknown) => {
        const { status } = normalizeHttpError(error);
        if (stillCurrent() && (status === HttpStatus.Unauthorized || status === HttpStatus.Forbidden)) {
          this.expireSession(token);
        }
        return throwError(() => error);
      }),
      tap((session) => {
        const current = this.sessionStore.user();
        if (!stillCurrent() || (current && current.id !== session.user.id)) {
          throw new Error('Session changed during refresh');
        }
        this.establishOnlineSession(session);
      }),
      finalize(() => {
        if (this.inflightRefresh?.result === result) this.inflightRefresh = undefined;
      }),
      shareReplay(1),
    );
    this.inflightRefresh = { generation, result };
    return result;
  }

  async tryRestoreSession(): Promise<boolean> {
    if (this.sessionStore.isAuthenticated() && !this.sessionStore.isOfflineSession()) {
      return true;
    }

    // Fast-path when browser already knows it is offline: restore Pro+ offline snapshot from IndexedDB
    if (typeof navigator !== 'undefined' && navigator.onLine === false) {
      return this.tryRestoreOfflineSnapshot();
    }

    let networkFailed = false;
    try {
      await firstValueFrom(
        this.refreshSingleFlight().pipe(
          catchError((err) => {
            networkFailed = isNetworkFailure(err);
            return of(null);
          }),
        ),
      );

      if (this.sessionStore.isAuthenticated()) {
        return true;
      }

      if (networkFailed) {
        return await this.tryRestoreOfflineSnapshot();
      }

      return false;
    } finally {
      this.sessionStore.markInitialized();
    }
  }

  private async tryRestoreOfflineSnapshot(): Promise<boolean> {
    try {
      const snapshot = await this.offlineStorage.readOfflineSessionSnapshot();
      if (!snapshot) {
        this.sessionStore.markInitialized();
        return false;
      }

      this.sessionStore.setOfflineSession(snapshot.user);
      await this.offlineStorage.hydrateIndex(snapshot.user.id);
      return true;
    } catch {
      this.sessionStore.markInitialized();
      return false;
    }
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.authApi.logout().pipe(catchError(() => of(undefined))));
    } finally {
      await this.offlineStorage.clearAllPrivateData();
      this.sessionStore.clearSession();
      await this.router.navigateByUrl('/auth/login');
    }
  }
}
