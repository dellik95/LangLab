export interface CourseFormModel {
  slug: string;
  targetLanguage: string;
  instructionLocale: string;
  levelCode: string;
  program: string;
  coverUrl: string;
  title: string;
  summary: string;
}

export function courseFields(value: CourseFormModel, levelScale: string) {
  if (
    !value.title.trim() ||
    !value.targetLanguage ||
    !value.instructionLocale ||
    !value.levelCode ||
    !levelScale
  )
    return null;
  return {
    title: value.title.trim(),
    summary: value.summary.trim(),
    levelScale,
    levelCode: value.levelCode,
    program: value.program.trim() || null,
    instructionLocale: value.instructionLocale,
    coverUrl: value.coverUrl.trim() || null,
  };
}
