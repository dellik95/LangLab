export const APP_ROUTES = {
  root: '',
  app: 'app',
  admin: 'admin',
  courses: 'courses',
  auth: 'auth',
  login: 'login',
  register: 'register',
  verifyEmail: 'verify-email',
  forgotPassword: 'forgot-password',
  resetPassword: 'reset-password',
  onboarding: 'onboarding',
  profile: 'profile',
  progress: 'progress',
  practice: 'practice',
  learningPath: 'learning-path',
  vocabulary: 'vocabulary',
  aiTutor: 'ai-tutor',
  aiTranslator: 'ai/translator',
  exercises: 'exercises',
  legal: 'legal',
  privacy: 'privacy',
  terms: 'terms',
  users: 'users',
} as const;

export const API_ROUTES = {
  healthLive: '/health/live',
  healthReady: '/health/ready',
  languages: '/api/languages',
  authRegister: '/api/auth/register',
  authLogin: '/api/auth/login',
  authRefresh: '/api/auth/refresh',
  authLogout: '/api/auth/logout',
  authVerifyEmail: '/api/auth/verify-email',
  authResendVerification: '/api/auth/resend-verification',
  authForgotPassword: '/api/auth/forgot-password',
  authResetPassword: '/api/auth/reset-password',
  me: '/api/me',
  meProfile: '/api/me/profile',
  meDashboard: '/api/me/dashboard',
  meProgress: '/api/me/progress',
  meRewardsSummary: '/api/me/rewards/summary',
  meLessons: '/api/me/lessons',
  practiceOverview: '/api/practice/overview',
  exercises: '/api/exercises',
  exerciseSessions: '/api/exercise-sessions',
  meEnrollments: '/api/me/enrollments',
  meLearningPath: '/api/me/learning-path',
  meWords: '/api/me/words',
  meWordsImportStarter: '/api/me/words/import-starter',
  meReviewsDue: '/api/me/reviews/due',
  meReviews: '/api/me/reviews',
  lexemes: '/api/lexemes',
  courses: '/api/courses',
  adminCourses: '/api/admin/courses',
  adminModules: '/api/admin/modules',
  adminLessons: '/api/admin/lessons',
  adminExercises: '/api/admin/exercises',
  lessons: '/api/lessons',
  speechVoices: '/api/speech/voices',
  speechSynthesize: '/api/speech/synthesize',
  aiTranslations: '/api/ai/translations',
  meTranslations: '/api/me/translations',
  aiQuota: '/api/ai/quota',
  aiReports: '/api/ai/reports',
  adminUsers: '/api/admin/users',
} as const;

export const HTTP_HEADERS = {
  acceptLanguage: 'Accept-Language',
  authorization: 'Authorization',
  idempotencyKey: 'Idempotency-Key',
  retryAfter: 'Retry-After',
} as const;

export const HTTP_METHODS = {
  post: 'POST',
} as const;

export enum HttpStatus {
  NetworkError = 0,
  BadRequest = 400,
  Unauthorized = 401,
  Forbidden = 403,
  NotFound = 404,
  Conflict = 409,
  TooManyRequests = 429,
  InternalServerError = 500,
}

export const STORAGE_KEYS = {
  uiLocale: 'langlab.uiLocale',
  theme: 'langlab.theme',
  speechVoice: 'langlab.speech.voice',
  speechRate: 'langlab.speech.rate',
} as const;

export const DEFAULT_LOCALES = {
  uk: 'uk',
  en: 'en',
  defaultUi: 'uk',
  defaultTarget: 'es',
} as const;
