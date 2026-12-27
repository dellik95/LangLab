import { ENTITLEMENT_KEYS, type EntitlementKey } from '../session/session.store';

export type LearningGoalId = 'travel' | 'work' | 'study' | 'relocation' | 'culture';

export interface GoalRecommendation {
  readonly goalId: LearningGoalId;
  readonly labelKey: string;
  readonly icon: string;
  readonly route: string;
  readonly ctaKey: string;
  readonly roleplayScenarioId: string;
  readonly requiredEntitlement: EntitlementKey;
}

const GOAL_KEYWORDS: Readonly<Record<string, readonly string[]>> = {
  travel: [
    'подорож', 'готел', 'міст', 'аеропорт', 'ресторан', 'кав', 'транспорт',
    'напрям', 'їжа', 'тапас', 'гастроном', 'погод', 'бронюв', 'travel', 'hotel', 'restaurant',
  ],
  work: [
    'робот', 'профес', 'кар’єр', 'кар\'єр', 'офіс', 'співбес', 'переговор',
    'лист', 'ділов', 'бізнес', 'час', 'розклад', 'план', 'work', 'career', 'business', 'interview',
  ],
  study: [
    'навчан', 'універс', 'дієслов', 'граматик', 'займенник', 'артикл', 'наголос',
    'читан', 'алфавіт', 'час', 'subjuntivo', 'умовн', 'study', 'grammar', 'verb',
  ],
  relocation: [
    'дім', 'квартир', 'кімнат', 'житл', 'оренд', 'лікар', 'здоров', 'аптек',
    'шопінг', 'магазин', 'міст', 'банк', 'переїзд', 'документ', 'побут', 'ціни', 'relocation', 'apartment',
  ],
  culture: [
    'культур', 'мистецтв', 'кіно', 'гастроном', 'традиц', 'свята', 'музик',
    'спілкуван', 'знайомств', 'друз', 'родин', 'хобі', 'вітан', 'іспан', 'culture', 'cafe',
  ],
};

export const GOAL_RECOMMENDATIONS: Readonly<Record<LearningGoalId, GoalRecommendation>> = {
  travel: {
    goalId: 'travel',
    labelKey: 'onboarding.goalTravel',
    icon: 'globe',
    route: '/app/ai/roleplay',
    ctaKey: 'goals.ctaTravel',
    roleplayScenarioId: 'hotel-checkin',
    requiredEntitlement: ENTITLEMENT_KEYS.aiRoleplay,
  },
  work: {
    goalId: 'work',
    labelKey: 'onboarding.goalWork',
    icon: 'briefcase',
    route: '/app/ai/roleplay',
    ctaKey: 'goals.ctaWork',
    roleplayScenarioId: 'job-interview-madrid',
    requiredEntitlement: ENTITLEMENT_KEYS.aiRoleplay,
  },
  study: {
    goalId: 'study',
    labelKey: 'onboarding.goalStudy',
    icon: 'book-open',
    route: '/app/ai/study-plan',
    ctaKey: 'goals.ctaStudy',
    roleplayScenarioId: 'cafe-smalltalk',
    requiredEntitlement: ENTITLEMENT_KEYS.aiTutor,
  },
  relocation: {
    goalId: 'relocation',
    labelKey: 'onboarding.goalRelocation',
    icon: 'home',
    route: '/app/ai/roleplay',
    ctaKey: 'goals.ctaRelocation',
    roleplayScenarioId: 'apartment-rental-valencia',
    requiredEntitlement: ENTITLEMENT_KEYS.aiRoleplay,
  },
  culture: {
    goalId: 'culture',
    labelKey: 'onboarding.goalCulture',
    icon: 'sparkles',
    route: '/app/ai/roleplay',
    ctaKey: 'goals.ctaCulture',
    roleplayScenarioId: 'cafe-smalltalk',
    requiredEntitlement: ENTITLEMENT_KEYS.aiRoleplay,
  },
};

export function getGoalLabelKey(goalId: string): string {
  const key = goalId.trim().toLowerCase() as LearningGoalId;
  return GOAL_RECOMMENDATIONS[key]?.labelKey ?? goalId;
}

export function getGoalRecommendations(goals: readonly string[]): readonly GoalRecommendation[] {
  const seen = new Set<string>();
  const result: GoalRecommendation[] = [];
  for (const raw of goals) {
    const id = raw.trim().toLowerCase() as LearningGoalId;
    if (seen.has(id)) continue;
    const rec = GOAL_RECOMMENDATIONS[id];
    if (rec) {
      seen.add(id);
      result.push(rec);
    }
  }
  return result;
}

export function matchesAnyGoal(text: string | null | undefined, goals: readonly string[]): boolean {
  if (!text || goals.length === 0) {
    return false;
  }

  const normalized = text.toLowerCase();
  for (const raw of goals) {
    const keywords = GOAL_KEYWORDS[raw.trim().toLowerCase()];
    if (!keywords) continue;
    if (keywords.some((kw) => normalized.includes(kw))) {
      return true;
    }
  }
  return false;
}
