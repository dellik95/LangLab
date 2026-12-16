import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export interface ExternalLoginDto {
  readonly id: string;
  readonly provider: string;
  readonly email: string;
  readonly linkedAtUtc: string;
}

export interface OidcStartResponseDto {
  readonly provider: string;
  readonly state: string;
  readonly nonce: string;
  readonly authorizationUrl: string;
  readonly expiresAtUtc: string;
}

@Service()
export class ExternalLoginsApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  listExternalLogins(): Observable<readonly ExternalLoginDto[]> {
    return this.http.get<readonly ExternalLoginDto[]>(this.url(API_ROUTES.meExternalLogins));
  }

  startOidc(provider: string): Observable<OidcStartResponseDto> {
    return this.http.post<OidcStartResponseDto>(this.url(`${API_ROUTES.authOidc}/${encodeURIComponent(provider)}/start`), {});
  }

  completeOidcCallback(provider: string, state: string, nonce: string, subject: string, email: string): Observable<ExternalLoginDto> {
    return this.http.post<ExternalLoginDto>(this.url(`${API_ROUTES.authOidc}/${encodeURIComponent(provider)}/callback`), {
      state,
      nonce,
      subject,
      email,
    });
  }

  unlinkExternalLogin(id: string): Observable<void> {
    return this.http.delete<void>(this.url(`${API_ROUTES.meExternalLogins}/${encodeURIComponent(id)}`));
  }
}
