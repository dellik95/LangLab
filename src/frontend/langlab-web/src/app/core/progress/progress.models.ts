export interface RewardsSummaryDto {
  readonly targetLanguage: string;
  readonly totalXp: number;
  readonly currentStreak: number;
  readonly longestStreak: number;
  readonly streakFreezes: number;
  readonly maxStreakFreezes: number;
  readonly weeklyActiveDays: number;
  readonly weeklyDaysForFreeze: number;
  readonly todayPoints: number;
  readonly dailyGoalPoints: number;
  readonly dailyGoalMetToday: boolean;
  readonly completedLessonsCount: number;
  readonly totalStudyMinutes: number;
}

export interface NextLessonRecommendationDto {
  readonly courseId: string;
  readonly courseSlug: string;
  readonly courseTitle: string;
  readonly courseLevelCode: string;
  readonly moduleId: string;
  readonly moduleTitle: string;
  readonly lessonId: string;
  readonly lessonTitle: string;
  readonly lastSectionId: string | null;
  readonly lessonProgressPercent: number;
  readonly courseProgressPercent: number;
  readonly courseCompletedLessons: number;
  readonly courseTotalLessons: number;
}

export interface WeeklyActivityDayDto {
  readonly date: string;
  readonly dayKey: string;
  readonly studyMinutes: number;
  readonly lessonsCompleted: number;
  readonly xpEarned: number;
  readonly goalMet: boolean;
}

export interface CourseProgressItemDto {
  readonly courseId: string;
  readonly slug: string;
  readonly title: string;
  readonly levelCode: string;
  readonly coverUrl: string | null;
  readonly totalLessons: number;
  readonly completedLessons: number;
  readonly progressPercent: number;
  readonly lastActivityAtUtc: string | null;
  readonly nextLessonId: string | null;
}

export interface RecentActivityItemDto {
  readonly id: string;
  readonly lessonId: string | null;
  readonly lessonTitle: string;
  readonly courseTitle: string;
  readonly kind: string;
  readonly durationMinutes: number;
  readonly xpDelta: number;
  readonly occurredAtUtc: string;
}

export interface SkillProgressDto {
  readonly skillKey: string;
  readonly percent: number;
  readonly completedCount: number;
  readonly targetCount: number;
}

export interface DashboardDto {
  readonly targetLanguage: string;
  readonly rewards: RewardsSummaryDto;
  readonly continueLearning: NextLessonRecommendationDto | null;
  readonly weeklyActivity: readonly WeeklyActivityDayDto[];
  readonly activeCourses: readonly CourseProgressItemDto[];
  readonly recentActivity: readonly RecentActivityItemDto[];
}

export interface StudentProgressOverviewDto {
  readonly targetLanguage: string;
  readonly periodDays: number;
  readonly rewards: RewardsSummaryDto;
  readonly overallProgressPercent: number;
  readonly totalPublishedLessons: number;
  readonly completedLessonsInPeriod: number;
  readonly studyMinutesInPeriod: number;
  readonly xpInPeriod: number;
  readonly activitySeries: readonly WeeklyActivityDayDto[];
  readonly skills: readonly SkillProgressDto[];
  readonly courses: readonly CourseProgressItemDto[];
  readonly recentActivity: readonly RecentActivityItemDto[];
  readonly nextGoal: NextLessonRecommendationDto | null;
}

export interface RecordLessonPositionRequest {
  readonly lastSectionId?: string | null;
  readonly activeDurationSec: number;
  readonly progressPercent?: number | null;
  readonly eventId?: string | null;
  readonly occurredAtUtc?: string;
  readonly expectedGeneration?: string;
  readonly expectedLessonVersion?: number;
}

export interface LessonPositionResultDto {
  readonly lessonId: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly lastSectionId: string | null;
  readonly activeDurationSec: number;
  readonly todayPoints: number;
  readonly dailyGoalPoints: number;
  readonly dailyGoalMetToday: boolean;
  readonly dailyGoalBonusXp: number;
  readonly updatedAtUtc: string;
}

export interface CompleteLessonRequest {
  readonly activeDurationSec?: number;
  readonly lastSectionId?: string | null;
  readonly stateJson?: string | null;
  readonly eventId?: string | null;
  readonly occurredAtUtc?: string;
  readonly expectedGeneration?: string;
  readonly expectedLessonVersion?: number;
}

export interface LessonCompletionResultDto {
  readonly lessonId: string;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly newlyCompleted: boolean;
  readonly xpAwarded: number;
  readonly dailyGoalBonusXp: number;
  readonly totalXp: number;
  readonly currentStreak: number;
  readonly longestStreak: number;
  readonly streakFreezes: number;
  readonly updatedAtUtc: string;
  readonly completedAtUtc: string | null;
}

export interface SaveLessonProgressPayload {
  readonly expectedGeneration?: string;
  readonly expectedLessonVersion?: number;
  readonly eventId?: string;
  readonly occurredAtUtc?: string;
  readonly activeDurationSec?: number;
  readonly resetTrainer?: boolean;
  readonly progressPercent: number;
  readonly isCompleted: boolean;
  readonly stateJson: string;
  readonly lastSectionId?: string | null;
}
