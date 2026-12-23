import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { API_ROUTES } from '../constants/api-routes';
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

@Service()
export class WordLookupService {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nStore);
  private readonly vocabApi = inject(VocabularyApiService);

  async lookup(
    term: string,
    targetLanguage: string,
    contextSentence?: string | null,
    lessonId?: string | null,
    lessonVersion?: number,
    useAiContext = false,
  ): Promise<LexemeLookupDto> {
    const cleaned = term.trim();
    const locale = this.i18n.locale();
    return firstValueFrom(this.http.post<LexemeLookupDto>(API_ROUTES.lexemeLookup, {
      language: targetLanguage, term: cleaned, locale, lessonId, lessonVersion, useAiContext,
      context: useAiContext ? contextSentence?.trim() : undefined,
    }));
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
        levelCode: dto.levelCode,
        partOfSpeech: dto.partOfSpeech || 'word',
        sourceType: 'Lesson',
      }),
    );

    return { ...dto, savedUserWordId: saved.id };
  }
}
