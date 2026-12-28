export type WordSourceTypeValue = 'Manual' | 'Lesson' | 'StarterPack' | 'AiTranslator' | 'AiTutor';
export type SrsCardStateValue = 'New' | 'Learning' | 'Review' | 'Relearning';
export type SrsRatingValue = 'Again' | 'Hard' | 'Good' | 'Easy';

export interface CourseEnrollmentDto {
  readonly enrollmentId: string;
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly startedAtUtc: string;
  readonly newlyEnrolled: boolean;
}

export interface LearningPathLessonItemDto {
  readonly lessonId: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
  readonly isCompleted: boolean;
  readonly progressPercent: number;
  readonly lexemeCount: number;
}

export interface LearningPathModuleDto {
  readonly moduleId: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
  readonly status: 'Completed' | 'Active' | 'Locked';
  readonly totalLessons: number;
  readonly completedLessons: number;
  readonly progressPercent: number;
  readonly nextLessonId: string | null;
  readonly lessons: readonly LearningPathLessonItemDto[];
}

export interface CefrLevelNodeDto {
  readonly levelCode: string;
  readonly courseSlug: string | null;
  readonly courseId: string | null;
  readonly courseTitle: string | null;
  readonly status: 'Completed' | 'Active' | 'Available' | 'Upcoming';
  readonly progressPercent: number;
}

export interface LearningPathDto {
  readonly targetLanguage: string;
  readonly activeCourseId: string | null;
  readonly activeCourseSlug: string | null;
  readonly activeCourseTitle: string | null;
  readonly activeCourseSummary: string | null;
  readonly activeCourseLevelCode: string | null;
  readonly isEnrolled: boolean;
  readonly overallProgressPercent: number;
  readonly completedModulesCount: number;
  readonly inProgressModulesCount: number;
  readonly remainingModulesCount: number;
  readonly nextLessonId: string | null;
  readonly nextLessonTitle: string | null;
  readonly nextModuleTitle: string | null;
  readonly levels: readonly CefrLevelNodeDto[];
  readonly modules: readonly LearningPathModuleDto[];
}

export interface LessonLexemeItemDto {
  readonly lexemeId: string;
  readonly lemma: string;
  readonly partOfSpeech: string;
  readonly levelCode: string;
  readonly pronunciationIpa: string | null;
  readonly grammarAttributesJson: string;
  readonly translation: string;
  readonly notes: string | null;
  readonly contextExample: string;
  readonly position: number;
  readonly savedUserWordId: string | null;
}

export interface UserWordDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly lexemeId: string | null;
  readonly lemma: string;
  readonly translation: string;
  readonly example: string;
  readonly topic: string;
  readonly levelCode: string;
  readonly partOfSpeech: string;
  readonly pronunciationIpa: string | null;
  readonly sourceType: WordSourceTypeValue;
  readonly sourceId: string | null;
  readonly isFavorite: boolean;
  readonly srsState: SrsCardStateValue;
  readonly dueAtUtc: string;
  readonly intervalDays: number;
  readonly repetitions: number;
  readonly isDue: boolean;
  readonly isMastered: boolean;
  readonly createdAtUtc: string;
  readonly deckIds?: readonly string[];
}

export interface DictionarySummaryDto {
  readonly totalWords: number;
  readonly dueCount: number;
  readonly masteredCount: number;
  readonly addedThisWeek: number;
}

export interface DictionaryResponseDto {
  readonly targetLanguage: string;
  readonly summary: DictionarySummaryDto;
  readonly topics: readonly string[];
  readonly items: readonly UserWordDto[];
}

export interface SaveUserWordRequest {
  readonly lexemeId?: string | null;
  readonly targetLanguage?: string | null;
  readonly lemma?: string | null;
  readonly translation?: string | null;
  readonly example?: string | null;
  readonly topic?: string | null;
  readonly levelCode?: string | null;
  readonly partOfSpeech?: string | null;
  readonly sourceType?: WordSourceTypeValue;
  readonly sourceId?: string | null;
  readonly deckId?: string | null;
}

export type VocabularyDeckColor = 'primary' | 'warm' | 'sky' | 'success' | 'rose' | 'violet';

export interface VocabularyDeckDto {
  readonly id: string;
  readonly targetLanguage: string;
  readonly title: string;
  readonly description: string;
  readonly icon: string;
  readonly color: VocabularyDeckColor;
  readonly isPinned: boolean;
  readonly wordCount: number;
  readonly dueCount: number;
  readonly masteredCount: number;
  readonly masteryPercent: number;
  readonly previewWords: readonly string[];
  readonly updatedAtUtc: string;
}

export interface VocabularyDecksResponseDto {
  readonly targetLanguage: string;
  readonly totalWordsCount: number;
  readonly unassignedWordsCount: number;
  readonly decks: readonly VocabularyDeckDto[];
}

export interface CreateVocabularyDeckRequest {
  readonly title: string;
  readonly description?: string | null;
  readonly icon?: string | null;
  readonly color?: VocabularyDeckColor | null;
  readonly targetLanguage?: string | null;
  readonly wordIds?: readonly string[] | null;
  readonly fromTopic?: string | null;
}

export interface UpdateVocabularyDeckRequest {
  readonly title?: string | null;
  readonly description?: string | null;
  readonly icon?: string | null;
  readonly color?: VocabularyDeckColor | null;
  readonly isPinned?: boolean | null;
}

export interface AutoOrganizeDecksResponseDto {
  readonly createdDecksCount: number;
  readonly assignedWordsCount: number;
  readonly decks: readonly VocabularyDeckDto[];
}

export interface PatchUserWordRequest {
  readonly translation?: string | null;
  readonly example?: string | null;
  readonly topic?: string | null;
  readonly levelCode?: string | null;
  readonly isFavorite?: boolean | null;
}

export interface SrsIntervalPreviewDto {
  readonly againMinutes: number;
  readonly hardDays: number;
  readonly goodDays: number;
  readonly easyDays: number;
}

export interface DueReviewCardDto {
  readonly version?: number;
  readonly userWordId: string;
  readonly targetLanguage: string;
  readonly lemma: string;
  readonly translation: string;
  readonly example: string;
  readonly clozeSentence: string;
  readonly topic: string;
  readonly levelCode: string;
  readonly partOfSpeech: string;
  readonly pronunciationIpa: string | null;
  readonly isFavorite: boolean;
  readonly state: SrsCardStateValue;
  readonly repetitions: number;
  readonly lapses: number;
  readonly dueAtUtc: string;
  readonly intervals: SrsIntervalPreviewDto;
}

export interface DueReviewsQueueDto {
  readonly targetLanguage: string;
  readonly algorithmVersion: string;
  readonly totalDueCount: number;
  readonly totalWordsCount: number;
  readonly cards: readonly DueReviewCardDto[];
}

export interface RateReviewCardResponse {
  readonly version?: number;
  readonly userWordId: string;
  readonly rating: SrsRatingValue;
  readonly algorithmVersion: string;
  readonly nextState: SrsCardStateValue;
  readonly previousDueAtUtc: string;
  readonly nextDueAtUtc: string;
  readonly newIntervalDays: number;
  readonly duplicateRequest: boolean;
}

export interface CompleteSrsSessionResponse {
  readonly reviewedCount: number;
  readonly xpAwarded: number;
  readonly dailyGoalBonusXp: number;
  readonly totalXp: number;
  readonly currentStreak: number;
}
