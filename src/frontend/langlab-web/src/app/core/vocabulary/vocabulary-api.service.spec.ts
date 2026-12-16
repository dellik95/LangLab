import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_ROUTES } from '../constants/api-routes';
import { VocabularyApiService } from './vocabulary-api.service';

describe('VocabularyApiService', () => {
  it('refreshes only the language returned by a successful save', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const api = TestBed.inject(VocabularyApiService);
    const http = TestBed.inject(HttpTestingController);
    const request = { lexemeId: 'lexeme' };
    const save = { method: 'POST', url: API_ROUTES.meWords };

    api.saveWord(request).subscribe();
    expect(api.revision('es')).toBe(0);
    http.expectOne(save).flush({ targetLanguage: 'es' });
    expect(api.revision('es')).toBe(1);
    expect(api.revision('fr')).toBe(0);

    const error = vi.fn();
    api.saveWord(request).subscribe({ error });
    http.expectOne(save).flush(null, { status: 409, statusText: 'Conflict' });
    expect(error).toHaveBeenCalledOnce();
    expect(api.revision('es')).toBe(1);
    http.verify();
  });
});
