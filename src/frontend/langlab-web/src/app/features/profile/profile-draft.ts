import { ReminderPreferenceDto } from '../../core/billing/billing-api.service';
import { isUiLocale } from '../../core/i18n/i18n.store';
import { PatchUserProfileDto, UserProfileDto } from '../../core/profile/profile-api.service';

// Only carry edits made against this baseline forward. A refresh never silently resubmits them.
export function rebaseDraft<T extends object>(baseline: T, draft: T, latest: T): T {
  const result = { ...latest };
  for (const key of Object.keys(baseline) as (keyof T)[]) {
    if (JSON.stringify(baseline[key]) !== JSON.stringify(draft[key])) result[key] = draft[key];
  }
  return result;
}

export function toProfileDraft(profile?: UserProfileDto) {
  return {
    displayName: profile?.displayName ?? '',
    uiLocale: profile?.uiLocale ?? '',
    theme: profile?.theme ?? 'System',
    timezone: profile?.timezone ?? '',
    levelCode: profile?.activeLanguageProfile.levelCode ?? '',
    dailyGoalPoints: profile ? String(profile.activeLanguageProfile.dailyGoalPoints) : '',
  };
}

type ProfileDraft = ReturnType<typeof toProfileDraft>;

export function toProfileRequest(draft: ProfileDraft, base: ProfileDraft, expectedVersion: number): PatchUserProfileDto {
  return {
    expectedVersion,
    displayName: draft.displayName.trim(),
    uiLocale: draft.uiLocale !== base.uiLocale && isUiLocale(draft.uiLocale) ? draft.uiLocale : undefined,
    theme: draft.theme,
    timezone: draft.timezone.trim(),
    levelCode: draft.levelCode !== base.levelCode ? draft.levelCode || undefined : undefined,
    dailyGoalPoints: draft.dailyGoalPoints && draft.dailyGoalPoints !== base.dailyGoalPoints ? Number(draft.dailyGoalPoints) : undefined,
  };
}

export function toReminderDraft(value?: ReminderPreferenceDto) {
  return {
    emailEnabled: value?.emailEnabled ?? false, pushEnabled: value?.pushEnabled ?? false,
    streakRiskEnabled: value?.streakRiskEnabled ?? false, srsDueEnabled: value?.srsDueEnabled ?? false,
    preferredLocalTime: value?.preferredLocalTime ?? '', timezone: value?.timezone ?? '',
    daysOfWeek: [...(value?.daysOfWeek ?? [])],
    quietHoursStart: value?.quietHoursStart ?? '', quietHoursEnd: value?.quietHoursEnd ?? '',
  };
}

export function toReminderRequest(draft: ReturnType<typeof toReminderDraft>, baseline: ReminderPreferenceDto) {
  return { ...draft, timezone: draft.timezone.trim(), expectedUpdatedAtUtc: baseline.updatedAtUtc };
}

export const validTime = (value: string): boolean => /^(?:[01]\d|2[0-3]):[0-5]\d$/.test(value);
