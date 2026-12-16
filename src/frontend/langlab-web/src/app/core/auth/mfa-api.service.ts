import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';
import { AuthSessionDto } from '../session/session.store';

export interface MfaStatusDto {
  readonly isEnabled: boolean;
  readonly enabledAtUtc: string | null;
  readonly remainingRecoveryCodes: number;
}

export interface MfaEnrollSetupDto {
  readonly secretBase32: string;
  readonly otpAuthUri: string;
  readonly issuer: string;
  readonly accountEmail: string;
}

export interface MfaEnabledResultDto {
  readonly isEnabled: boolean;
  readonly recoveryCodes: readonly string[];
}

@Service()
export class MfaApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  getMfaStatus(): Observable<MfaStatusDto> {
    return this.http.get<MfaStatusDto>(this.url(API_ROUTES.meMfa));
  }

  beginMfaEnroll(currentPassword: string): Observable<MfaEnrollSetupDto> {
    return this.http.post<MfaEnrollSetupDto>(this.url(`${API_ROUTES.meMfa}/enroll`), { currentPassword });
  }

  confirmMfaEnroll(code: string): Observable<MfaEnabledResultDto> {
    return this.http.post<MfaEnabledResultDto>(this.url(`${API_ROUTES.meMfa}/confirm`), { code });
  }

  disableMfa(currentPassword: string): Observable<MfaStatusDto> {
    return this.http.post<MfaStatusDto>(this.url(`${API_ROUTES.meMfa}/disable`), { currentPassword });
  }

  verifyMfaLogin(challengeToken: string, code: string): Observable<AuthSessionDto> {
    return this.http.post<AuthSessionDto>(
      this.url(API_ROUTES.authMfaVerify),
      { challengeToken, code },
      { withCredentials: true },
    );
  }
}
