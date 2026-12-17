import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';

export interface MediaAssetDto {
  readonly id: string;
  readonly publicUrl: string;
  readonly fileName: string;
  readonly mimeType: string;
  readonly sizeBytes: number;
  readonly sha256: string;
  readonly kind: 'Image' | 'Audio' | 'Document' | string;
  readonly altText: string | null;
  readonly language: string | null;
  readonly transcriptText: string | null;
  readonly subtitlesVtt: string | null;
  readonly scanStatus: string;
  readonly uploadedBy: string | null;
  readonly createdAtUtc: string;
}

export interface MediaAssetsPageDto {
  readonly items: readonly MediaAssetDto[];
  readonly totalCount: number;
  readonly page: number;
  readonly pageSize: number;
}

@Service()
export class MediaApiService {
  private readonly http = inject(HttpClient);

  queryMedia(query: { search?: string; kind?: string; language?: string; page?: number; pageSize?: number }): Observable<MediaAssetsPageDto> {
    let params = new HttpParams()
      .set('page', String(query.page ?? 1))
      .set('pageSize', String(query.pageSize ?? 24));
    if (query.search) params = params.set('search', query.search);
    if (query.kind && query.kind !== 'all') params = params.set('kind', query.kind);
    if (query.language && query.language !== 'all') params = params.set('language', query.language);
    return this.http.get<MediaAssetsPageDto>('/api/admin/media', { params });
  }

  uploadMedia(formData: FormData): Observable<MediaAssetDto> {
    return this.http.post<MediaAssetDto>('/api/admin/media', formData);
  }

  updateMediaMetadata(
    id: string,
    payload: { altText: string | null; language: string | null; transcriptText: string | null; subtitlesVtt: string | null },
  ): Observable<MediaAssetDto> {
    return this.http.patch<MediaAssetDto>(`/api/admin/media/${encodeURIComponent(id)}`, payload);
  }

  deleteMedia(id: string): Observable<void> {
    return this.http.delete<void>(`/api/admin/media/${encodeURIComponent(id)}`);
  }
}
