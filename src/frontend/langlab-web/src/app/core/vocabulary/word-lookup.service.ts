import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_ROUTES } from '../constants/app.constants';
import { I18nStore } from '../i18n/i18n.store';
import { VocabularyApiService } from './vocabulary-api.service';

export interface LexemeLookupDto {
  readonly term: string;
  readonly lemma: string;
  readonly targetLanguage: string;
  readonly translation: string;
  readonly partOfSpeech: string;
  readonly levelCode: string;
  readonly pronunciationIpa: string | null;
  readonly grammarNote: string | null;
  readonly contextExample: string;
  readonly source: string;
  readonly lexemeId: string | null;
  readonly savedUserWordId: string | null;
}

@Injectable({ providedIn: 'root' })
export class WordLookupService {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nStore);
  private readonly vocabApi = inject(VocabularyApiService);
  private readonly cache = new Map<string, LexemeLookupDto>();

  async lookup(
    term: string,
    targetLanguage: string,
    contextSentence?: string | null,
    lessonId?: string | null,
  ): Promise<LexemeLookupDto> {
    const cleaned = term.trim();
    const locale = this.i18n.locale();
    const cacheKey = this.buildKey(targetLanguage, locale, cleaned, contextSentence ?? '');

    const cached = this.cache.get(cacheKey);
    if (cached) {
      return { ...cached, source: cached.source === 'AiLive' ? 'AiCached' : cached.source };
    }

    let params = new HttpParams()
      .set('language', targetLanguage)
      .set('term', cleaned)
      .set('locale', locale);

    if (contextSentence?.trim()) {
      params = params.set('context', contextSentence.trim().slice(0, 240));
    }
    if (lessonId) {
      params = params.set('lessonId', lessonId);
    }

    const dto = await firstValueFrom(
      this.http.get<LexemeLookupDto>(API_ROUTES.lexemeLookup, { params }),
    );
    this.cache.set(cacheKey, dto);
    return dto;
  }

  async saveToDictionary(
    dto: LexemeLookupDto,
    contextSentence?: string | null,
  ): Promise<LexemeLookupDto> {
    const saved = await firstValueFrom(
      this.vocabApi.saveWord({
        lexemeId: dto.lexemeId,
        targetLanguage: dto.targetLanguage,
        lemma: dto.lemma,
        translation: dto.translation,
        example: contextSentence?.trim() || dto.contextExample || dto.lemma,
        topic: 'Lesson',
        levelCode: dto.levelCode || 'A1',
        partOfSpeech: dto.partOfSpeech || 'word',
        sourceType: 'Lesson',
      }),
    );

    const updated: LexemeLookupDto = {
      ...dto,
      savedUserWordId: saved.id,
    };

    const locale = this.i18n.locale();
    const cacheKey = this.buildKey(dto.targetLanguage, locale, dto.term, contextSentence ?? '');
    this.cache.set(cacheKey, updated);
    return updated;
  }

  private buildKey(language: string, locale: string, term: string, context: string): string {
    return `${language.toLowerCase()}|${locale}|${term.toLowerCase()}|${context.trim().slice(0, 80).toLowerCase()}`;
  }
}
