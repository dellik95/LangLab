import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL, buildApiUrl } from '../api/api-config';
import { SESSION_API_ROUTES } from '../constants/app.constants';
import { AuthenticatedUserDto, AuthSessionDto } from '../session/session.store';

export interface LoginRequestDto {
  readonly email: string;
  readonly password: string;
  readonly rememberMe: boolean;
}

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
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authRegister),
      payload,
    );
  }

  verifyEmail(token: string): Observable<VerifyEmailResponseDto> {
    return this.http.post<VerifyEmailResponseDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authVerifyEmail),
      { token },
    );
  }

  resendVerification(email: string): Observable<RegisterAcceptedDto> {
    return this.http.post<RegisterAcceptedDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authResendVerification),
      { email },
    );
  }

  login(payload: LoginRequestDto): Observable<AuthSessionDto> {
    return this.http.post<AuthSessionDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authLogin),
      payload,
      { withCredentials: true },
    );
  }

  refresh(): Observable<AuthSessionDto> {
    return this.http.post<AuthSessionDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authRefresh),
      {},
      { withCredentials: true },
    );
  }

  logout(): Observable<void> {
    return this.http.post<void>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authLogout),
      {},
      { withCredentials: true },
    );
  }

  getMe(): Observable<AuthenticatedUserDto> {
    return this.http.get<AuthenticatedUserDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.me),
    );
  }

  forgotPassword(email: string): Observable<RegisterAcceptedDto> {
    return this.http.post<RegisterAcceptedDto>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authForgotPassword),
      { email },
    );
  }

  resetPassword(token: string, newPassword: string): Observable<{ status: string; message: string }> {
    return this.http.post<{ status: string; message: string }>(
      buildApiUrl(this.apiBaseUrl, SESSION_API_ROUTES.authResetPassword),
      { token, newPassword },
      { withCredentials: true },
    );
  }
}
