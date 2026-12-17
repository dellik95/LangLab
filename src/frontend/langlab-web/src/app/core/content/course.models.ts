export interface CourseSnapshot {
  readonly id: string;
  readonly slug: string;
  readonly targetLanguage: string;
  readonly instructionLocale: string;
  readonly levelScale: string;
  readonly levelCode: string;
  readonly program?: string | null;
  readonly title: string;
  readonly summary: string;
  readonly coverUrl: string | null;
}

export interface PublicCourseCardDto extends CourseSnapshot {
  readonly moduleCount: number;
  readonly lessonCount: number;
}

export interface PublicSyllabusLessonDto {
  readonly id: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
}

export interface PublicSyllabusModuleDto {
  readonly id: string;
  readonly title: string;
  readonly summary: string;
  readonly position: number;
  readonly lessons: readonly PublicSyllabusLessonDto[];
}

export interface PublicCourseDetailDto extends CourseSnapshot {
  readonly modules: readonly PublicSyllabusModuleDto[];
}

export interface LessonProgressDto {
  readonly trainerGeneration?: string;
  readonly lessonId: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly updatedAtUtc: string;
  readonly completedAtUtc: string | null;
  readonly lastSectionId?: string | null;
  readonly activeDurationSec?: number;
}

export interface CourseProgressSummaryDto {
  readonly courseId: string;
  readonly courseSlug: string;
  readonly totalLessons: number;
  readonly completedLessons: number;
  readonly progressPercent: number;
  readonly completedLessonIds: readonly string[];
}

export interface PublishedLessonDto {
  readonly lessonVersion?: number;
  readonly id: string;
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly moduleId: string;
  readonly moduleTitle: string;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly previousLessonId: string | null;
  readonly nextLessonId: string | null;
  readonly syllabus: readonly PublicSyllabusModuleDto[];
  readonly progress: LessonProgressDto | null;
  readonly completedLessonIds: readonly string[];
}
