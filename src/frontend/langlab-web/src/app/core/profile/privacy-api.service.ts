import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';

export interface DataRequestDto {
  readonly id: string;
  readonly type: 'Export' | 'Delete';
  readonly status: 'Pending' | 'Completed' | 'Expired' | 'Failed';
  readonly expiresAtUtc: string;
  readonly completedAtUtc: string | null;
  readonly createdAtUtc: string;
  readonly downloadUrl: string | null;
  readonly isExpired: boolean;
}

@Injectable({ providedIn: 'root' })
export class PrivacyApiService {
  private readonly http = inject(HttpClient);

  listRequests(): Observable<readonly DataRequestDto[]> {
    return this.http.get<readonly DataRequestDto[]>(API_ROUTES.meDataRequests);
  }

  requestExport(): Observable<DataRequestDto> {
    return this.http.post<DataRequestDto>(API_ROUTES.meDataRequests, { type: 'Export' });
  }

  requestAccountDeletion(currentPassword: string): Observable<DataRequestDto> {
    return this.http.post<DataRequestDto>(API_ROUTES.meDataRequests, {
      type: 'Delete',
      currentPassword,
    });
  }

  downloadExport(downloadUrl: string): Observable<Blob> {
    return this.http.get(downloadUrl, { responseType: 'blob' });
  }
}
