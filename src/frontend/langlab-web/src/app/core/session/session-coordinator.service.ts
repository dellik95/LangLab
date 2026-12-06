import { inject, Service } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, of, shareReplay, tap, throwError } from 'rxjs';
import { AuthApiService } from '../auth/auth-api.service';
import { OfflineStorageService } from '../offline/offline-storage.service';
import { AuthSessionDto, SessionStore } from './session.store';

@Service()
export class SessionCoordinator {
  private readonly authApi = inject(AuthApiService);
  private readonly offlineStorage = inject(OfflineStorageService);
  private readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);

  private inflightRefresh$: Observable<AuthSessionDto> | null = null;

  refreshSingleFlight(): Observable<AuthSessionDto> {
    if (!this.inflightRefresh$) {
      this.inflightRefresh$ = this.authApi.refresh().pipe(
        tap((session) => this.sessionStore.setSession(session)),
        catchError((error) => {
          this.sessionStore.clearSession();
          return throwError(() => error);
        }),
        finalize(() => {
          this.inflightRefresh$ = null;
        }),
        shareReplay(1),
      );
    }

    return this.inflightRefresh$;
  }

  async tryRestoreSession(): Promise<boolean> {
    if (this.sessionStore.isAuthenticated()) {
      return true;
    }

    try {
      await firstValueFrom(this.refreshSingleFlight().pipe(catchError(() => of(null))));
      return this.sessionStore.isAuthenticated();
    } finally {
      this.sessionStore.markInitialized();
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
