import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { injectApiUrl } from '../api/api-config';
import { API_ROUTES } from '../constants/app.constants';

export interface TranslationFieldPairDto {
  readonly entityType: string;
  readonly entityId: string;
  readonly field: string;
  readonly baseLocale: string;
  readonly baseValue: string;
  readonly targetLocale: string;
  readonly translatedValue: string;
  readonly effectiveValue: string;
  readonly usingFallback: boolean;
}

@Service()
export class ContentTranslationsApiService {
  private readonly http = inject(HttpClient);
  private readonly url = injectApiUrl();

  getTranslations(locale: string, courseId?: string): Observable<readonly TranslationFieldPairDto[]> {
    let params = new HttpParams().set('locale', locale);
    if (courseId) params = params.set('courseId', courseId);
    return this.http.get<readonly TranslationFieldPairDto[]>(this.url(API_ROUTES.adminContentTranslations), { params });
  }

  upsertTranslation(payload: { entityType: string; entityId: string; field: string; locale: string; value: string }): Observable<TranslationFieldPairDto> {
    return this.http.patch<TranslationFieldPairDto>(this.url(API_ROUTES.adminContentTranslations), payload);
  }
}
