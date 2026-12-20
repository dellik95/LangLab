export const learningOptions = {
  levels: ['A1', 'B1', 'B2', 'C1'],
  programs: ['Travel', 'Work'],
  goals: ['travel'], interests: ['daily-life'],
  tutorModes: ['grammar'], writingTypes: ['email'], exerciseTypes: ['Mixed'],
  exerciseMinCount: 1, exerciseMaxCount: 4, defaultExerciseCount: 3,
  dailyGoalPoints: [30, 50], defaultDailyGoalPoints: 50, defaultAiLevel: 'B1',
  levelScale: 'CEFR', instructionLocales: ['uk', 'en'],
  languages: [
    { code: 'es', nativeName: 'Español', isEnabled: true, displayNames: {}, specialChars: ['ñ', 'á', 'é', 'í', 'ó', 'ú', 'ü', '¿', '¡'], writingDirection: 'ltr' },
    { code: 'de', nativeName: 'Deutsch', isEnabled: true, displayNames: {}, specialChars: ['ß'], writingDirection: 'ltr' },
  ],
};
