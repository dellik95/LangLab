import { HttpClient, httpResource } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/api-routes';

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

interface OidcProviderAvailabilityDto {
  readonly provider: string;
  readonly enabledByFlag: boolean;
  readonly configured: boolean;
  readonly ready: boolean;
}

interface OidcProvidersResponseDto {
  readonly google: OidcProviderAvailabilityDto;
}

@Service()
export class ExternalLoginsApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  providersResource() {
    return httpResource<OidcProvidersResponseDto>(() => this.url(API_ROUTES.authOidc + '/providers'));
  }

  googleLoginUrl(returnUrl: string | null): string {
    const query = new URLSearchParams({ flow: 'login' });
    if (returnUrl?.startsWith('/') && !returnUrl.startsWith('//')) query.set('returnUrl', returnUrl);
    return this.url(API_ROUTES.authOidc + '/google/authorize?' + query.toString());
  }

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
