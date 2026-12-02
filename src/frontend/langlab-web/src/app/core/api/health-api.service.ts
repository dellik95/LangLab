import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import { API_BASE_URL, buildApiUrl } from './api-config';

export interface HealthDto {
  readonly status: string;
  readonly timestampUtc?: string;
}

@Service()
export class HealthApiService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);

  getLiveness(): Observable<HealthDto> {
    return this.http.get<HealthDto>(buildApiUrl(this.apiBaseUrl, API_ROUTES.healthLive));
  }

  getReadiness(): Observable<HealthDto> {
    return this.http.get<HealthDto>(buildApiUrl(this.apiBaseUrl, API_ROUTES.healthReady));
  }
}
