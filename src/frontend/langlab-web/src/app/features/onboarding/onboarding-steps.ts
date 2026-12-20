import { PatchUserProfileDto } from '../../core/profile/profile-api.service';

export function toggleChoice(items: readonly string[], id: string): readonly string[] {
  return items.includes(id) ? items.filter(value => value !== id) : [...items, id];
}

export function onboardingRequest(step: number, draft: PatchUserProfileDto): PatchUserProfileDto {
  const base = { expectedVersion: draft.expectedVersion, activeTargetLanguage: draft.activeTargetLanguage };
  switch (step) {
    case 1: return { ...base, onboardingStep: 'Goals', goals: draft.goals };
    case 2: return { ...base, onboardingStep: 'Level', levelCode: draft.levelCode || undefined };
    case 3: return { ...base, onboardingStep: 'Interests', interests: draft.interests };
    case 4: return {
      ...base, onboardingStep: 'Completed', completeOnboarding: true,
      dailyGoalPoints: draft.dailyGoalPoints || undefined, uiLocale: draft.uiLocale, timezone: draft.timezone,
    };
    default: throw new RangeError('Unknown onboarding step');
  }
}
