import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export interface RegisterRequestDto {
  readonly email: string;
  readonly password: string;
  readonly displayName: string;
  readonly uiLocale: string;
  readonly acceptedPrivacyVersion: string;
  readonly acceptedTermsVersion: string;
  readonly confirmedMinimumAge: boolean;
}

export interface RegisterAcceptedDto {
  readonly status: string;
  readonly message: string;
}

export interface VerifyEmailResponseDto {
  readonly status: string;
  readonly message: string;
}

export const LEGAL_DOCUMENT_VERSIONS = {
  privacy: '2026-01',
  terms: '2026-01',
} as const;

@Service()
export class AuthApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  register(payload: RegisterRequestDto): Observable<RegisterAcceptedDto> {
    return this.http.post<RegisterAcceptedDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.authRegister),
      payload,
    );
  }

  verifyEmail(token: string): Observable<VerifyEmailResponseDto> {
    return this.http.post<VerifyEmailResponseDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.authVerifyEmail),
      { token },
    );
  }

  resendVerification(email: string): Observable<RegisterAcceptedDto> {
    return this.http.post<RegisterAcceptedDto>(
      buildApiUrl(this.apiBaseUrl, API_ROUTES.authResendVerification),
      { email },
    );
  }
}
