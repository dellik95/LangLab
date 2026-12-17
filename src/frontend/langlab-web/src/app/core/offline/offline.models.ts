import type { AuthenticatedUserDto } from '../session/session.store';

export const INITIAL_TRAINER_GENERATION = '00000000-0000-0000-0000-000000000000';

export interface OfflineLessonPackageDto {
  readonly lessonId: string;
  readonly moduleId: string;
  readonly moduleTitle: string;
  readonly modulePosition: number;
  readonly lessonPosition: number;
  readonly slug: string;
  readonly title: string;
  readonly summary: string;
  readonly theoryText: string;
  readonly examplesText: string;
  readonly contentJson: string | null;
  readonly revisionNumber: number;
  readonly lessonVersion?: number;
}

export interface OfflineCourseManifestDto {
  readonly trainerGenerations?: Readonly<Record<string, string>>;
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly targetLanguage: string;
  readonly levelCode: string;
  readonly manifestVersion: number;
  readonly checksumSha256: string;
  readonly generatedAtUtc: string;
  readonly lessons: readonly OfflineLessonPackageDto[];
  readonly summary?: string;
  readonly coverUrl?: string | null;
  readonly instructionLocale?: string;
  readonly levelScale?: string;
  readonly program?: string | null;
}

export interface LocalOfflineLessonProgress {
  readonly eventId?: string;
  readonly trainerGeneration?: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly lastSectionId: string | null;
  readonly updatedAtUtc: string;
  readonly completedAtUtc: string | null;
}

export interface StoredOfflinePackage {
  readonly storageKey: string; // `${userId}:${courseId}`
  readonly userId: string;
  readonly courseId: string;
  readonly downloadedAtUtc: string;
  readonly needsRefresh?: boolean;
  readonly manifest: OfflineCourseManifestDto;
  readonly localProgress?: Readonly<Record<string, LocalOfflineLessonProgress>>;
}

export interface OfflineQueuedAction {
  readonly sequence?: number;
  readonly expectedGeneration?: string;
  readonly resetTrainer?: boolean;
  readonly clientEventId: string;
  readonly userId: string;
  readonly lessonId: string;
  readonly lessonTitle: string;
  readonly kind: 'lesson_progress' | 'exercise_attempt';
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly activeDurationSec: number;
  readonly expectedRevisionNumber: number;
  readonly expectedLessonVersion?: number;
  readonly occurredAtUtc: string;
  readonly stateJson?: string | null;
  readonly lastSectionId?: string | null;
}

export interface OfflineSyncItemResultDto {
  readonly clientEventId: string;
  readonly lessonId: string;
  readonly status: 'Applied' | 'Duplicate' | 'RevokedAccess' | 'StaleRevision' | 'Invalid' | 'Conflict';
  readonly reason: string | null;
}

export interface OfflineSyncBatchResponse {
  readonly appliedCount: number;
  readonly duplicateCount: number;
  readonly rejectedCount: number;
  readonly results: readonly OfflineSyncItemResultDto[];
}

export interface OfflineSessionSnapshot {
  readonly user: AuthenticatedUserDto;
  readonly cachedAtUtc: string;
  readonly expiresAtUtc: string;
}
