import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injector, Service } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, of, shareReplay, tap, throwError } from 'rxjs';
import { ApiErrorKind, isApiError, normalizeHttpError } from '../api/api-error.model';
import { AuthApiService } from '../auth/auth-api.service';
import { HttpStatus } from '../constants/app.constants';
import { OfflineSessionCache } from '../offline/offline-session-cache';
import { SessionInvalidation } from './session-invalidation';
import { SessionLocale } from './session-locale';
import { AuthenticatedUserDto, AuthSessionDto, SessionStore } from './session.store';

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
  private readonly locale = inject(SessionLocale);
  private readonly injector = inject(Injector);
  private readonly invalidation = inject(SessionInvalidation);
  private readonly offlineStorage = inject(OfflineSessionCache);
  private readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  private accessRevision = 0;
  private inflightRefresh?: { generation: number; result: Observable<AuthSessionDto> };

  establishOnlineSession(session: AuthSessionDto): void {
    this.acceptSession(session, true);
  }

  private acceptSession(session: AuthSessionDto, newLogin: boolean): void {
    const previous = this.sessionStore.user();
    const previousAccess = this.sessionStore.hasOfflineAccess();
    this.sessionStore.setSession(session, newLogin);
    if (newLogin || !previous) this.locale.reset(session.user.uiLocale);
    this.syncAccess(previous, previousAccess, newLogin);
  }

  private syncAccess(previous: AuthenticatedUserDto | null, previousAccess: boolean, newLogin: boolean): void {
    const user = this.sessionStore.user();
    if (!user) return;
    if (previous && (newLogin || previousAccess !== this.sessionStore.hasOfflineAccess() ||
        previous.planCode !== user.planCode)) this.invalidation.progress.next();

    if ((previous && previous.id !== user.id) || !this.sessionStore.hasOfflineAccess()) {
      void this.offlineStorage.clearAllPrivateData();
    }
    if (this.sessionStore.hasOfflineAccess()) {
      void this.offlineStorage.saveOfflineSessionSnapshot(user);
      void this.hydrateIndex(user.id);
    }
  }

  private async hydrateIndex(userId: string): Promise<void> {
    const generation = this.sessionStore.sessionGeneration();
    try {
      const { OfflineStorageService } = await import('../offline/offline-storage.service');
      if (this.sessionStore.sessionGeneration() !== generation || !this.sessionStore.hasOfflineAccess()) return;
      await this.injector.get(OfflineStorageService).hydrateIndex(userId);
    } catch {
      // Loading an optional package index must not block authentication.
    }
  }

  async reloadAccess(): Promise<boolean> {
    const generation = this.sessionStore.sessionGeneration();
    const token = this.sessionStore.accessToken();
    if (!token) return false;
    const revision = this.accessRevision;
    const updated = await firstValueFrom(this.authApi.getMe());
    const current = this.sessionStore.user();
    if (!current || updated.id !== current.id || generation !== this.sessionStore.sessionGeneration() ||
        revision !== this.accessRevision) return false;
    this.accessRevision++;
    const previousAccess = this.sessionStore.hasOfflineAccess();
    this.sessionStore.updateUser({
      ...current, roles: updated.roles, scopedRoles: updated.scopedRoles,
      planCode: updated.planCode, entitlements: updated.entitlements,
    });
    this.syncAccess(current, previousAccess, false);
    return true;
  }

  clearSession(): Promise<void> {
    this.sessionStore.clearSession();
    this.locale.reset();
    this.invalidation.progress.next();
    return this.offlineStorage.clearAllPrivateData();
  }

  expireSession(expectedToken: string | null): void {
    if (expectedToken !== this.sessionStore.accessToken()) return;
    const redirect = this.sessionStore.isAuthenticated() && !this.router.url.startsWith('/auth/');
    void this.clearSession();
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
    const accessRevision = this.accessRevision;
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
        // A later access check may already have applied a new subscription.
        const access = current && accessRevision !== this.accessRevision ? current : session.user;
        const user = current ? {
          ...session.user, roles: access.roles, scopedRoles: access.scopedRoles,
          planCode: access.planCode, entitlements: access.entitlements,
          uiLocale: current.uiLocale, displayName: current.displayName,
          activeTargetLanguage: current.activeTargetLanguage, onboardingCompleted: current.onboardingCompleted,
        } : session.user;
        this.acceptSession({ ...session, user }, false);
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
    const generation = this.sessionStore.sessionGeneration();
    try {
      const snapshot = await this.offlineStorage.readOfflineSessionSnapshot();
      if (generation !== this.sessionStore.sessionGeneration()) return this.sessionStore.isAuthenticated();
      if (!snapshot) {
        this.sessionStore.markInitialized();
        return false;
      }

      this.sessionStore.setOfflineSession(snapshot.user);
      this.locale.reset(snapshot.user.uiLocale);
      await this.hydrateIndex(snapshot.user.id);
      return true;
    } catch {
      this.sessionStore.markInitialized();
      return false;
    }
  }

  async logout(): Promise<void> {
    const logout = firstValueFrom(this.authApi.logout().pipe(catchError(() => of(undefined))));
    const cleanup = this.clearSession();
    const generation = this.sessionStore.sessionGeneration();
    await Promise.all([logout, cleanup]);
    if (generation === this.sessionStore.sessionGeneration()) await this.router.navigateByUrl('/auth/login');
  }
}
